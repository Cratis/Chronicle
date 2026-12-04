// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Projections;
using MongoDB.Driver;
using ProjectionFutureMongo = Cratis.Chronicle.Storage.MongoDB.Projections.ProjectionFuture;

namespace Cratis.Chronicle.Storage.MongoDB.Projections;

/// <summary>
/// Represents a MongoDB implementation of <see cref="IProjectionFuturesStorage"/>.
/// </summary>
/// <param name="database">The <see cref="IEventStoreNamespaceDatabase"/> to use.</param>
/// <param name="jsonSerializerOptions">The JSON serializer options.</param>
public class ProjectionFuturesStorage(IEventStoreNamespaceDatabase database, JsonSerializerOptions jsonSerializerOptions) : IProjectionFuturesStorage
{
    readonly IMongoCollection<ProjectionFutureMongo> _collection = database.GetCollection<ProjectionFutureMongo>(WellKnownCollectionNames.ProjectionFutures);
    readonly ConcurrentDictionary<string, byte> _ensuredIndexes = new();

    /// <summary>Gets the indexes for listing and finding projection futures.</summary>
    internal static IReadOnlyList<CreateIndexModel<ProjectionFutureMongo>> Indexes { get; } =
    [
        new(
            Builders<ProjectionFutureMongo>.IndexKeys.Ascending(future => future.ProjectionId),
            new CreateIndexOptions { Name = "projectionId", Background = true }),
        new(
            Builders<ProjectionFutureMongo>.IndexKeys
                .Ascending(future => future.ProjectionId)
                .Ascending(future => future.ParentPath)
                .Ascending(future => future.CanonicalParentKey),
            new CreateIndexOptions { Name = "projectionId_parentPath_canonicalParentKey", Background = true })
    ];

    /// <inheritdoc/>
    public async Task Save(ProjectionId projectionId, Concepts.Projections.ProjectionFuture future)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Id, future.Id));

        await _collection.ReplaceOneAsync(
            filter,
            future.ToMongoDB(jsonSerializerOptions),
            new ReplaceOptions { IsUpsert = true });
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Concepts.Projections.ProjectionFuture>> GetForProjection(ProjectionId projectionId)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId);

        var cursor = await _collection.FindAsync(filter);
        var documents = await cursor.ToListAsync();

        return documents.Select(future => future.ToKernel(jsonSerializerOptions)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Concepts.Projections.ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey)
    {
        await EnsureIndexes();
        var filters = Builders<ProjectionFutureMongo>.Filter;
        var filter = filters.Eq(f => f.ProjectionId, projectionId) &
            filters.Eq(f => f.ParentPath, parentPath.Path) &
            filters.In(f => f.CanonicalParentKey, [canonicalKey, null]);
        var documents = await _collection.Find(filter).ToListAsync();

        return documents.Select(future => future.ToKernel(jsonSerializerOptions)).ToArray();
    }

    /// <inheritdoc/>
    public async Task Remove(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Id, futureId));

        await _collection.DeleteOneAsync(filter);
    }

    /// <inheritdoc/>
    public async Task RemoveAllForProjection(ProjectionId projectionId)
    {
        var filter = Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId);

        await _collection.DeleteManyAsync(filter);
    }

    Task EnsureIndexes() => _collection.EnsureIndexesOnceAsync(_ensuredIndexes, Indexes.ToArray());
}
