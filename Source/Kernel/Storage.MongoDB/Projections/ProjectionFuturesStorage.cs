// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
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
            new CreateIndexOptions { Name = "projectionId_parentPath_canonicalParentKey", Background = true }),
        new(
            Builders<ProjectionFutureMongo>.IndexKeys
                .Ascending(future => future.ProjectionId)
                .Ascending(future => future.State),
            new CreateIndexOptions { Name = "projectionId_state", Background = true })
    ];

    static FilterDefinition<ProjectionFutureMongo> Pending { get; } = Builders<ProjectionFutureMongo>.Filter.Or(
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.State, null),
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.State, 0),
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.State, ProjectionFutureMongo.PendingReferenceState));

    static FilterDefinition<ProjectionFutureMongo> Parked { get; } = Builders<ProjectionFutureMongo>.Filter.In(
        f => f.State,
        [ProjectionFutureMongo.ParkedState, ProjectionFutureMongo.ParkedReferenceState]);

    static FilterDefinition<ProjectionFutureMongo> References { get; } = Builders<ProjectionFutureMongo>.Filter.In(
        f => f.State,
        [ProjectionFutureMongo.PendingReferenceState, ProjectionFutureMongo.ParkedReferenceState]);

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
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Pending);

        var cursor = await _collection.FindAsync(filter);
        var documents = await cursor.ToListAsync();

        return documents.Select(future => future.ToKernel(jsonSerializerOptions)).ToArray();
    }

    /// <inheritdoc/>
    public async Task Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Id, futureId));

        // Update only: never an upsert, so parking a future that was resolved elsewhere does not bring it back.
        var update = Builders<ProjectionFutureMongo>.Update
            .Set(f => f.ParkedAt, at)
            .Set(f => f.ParkReason, reason.Value);
        var options = new UpdateOptions { IsUpsert = false };
        var filters = Builders<ProjectionFutureMongo>.Filter;
        var result = await _collection.UpdateOneAsync(filter & References, update.Set(f => f.State, ProjectionFutureMongo.ParkedReferenceState), options);
        if (result.MatchedCount == 0)
        {
            await _collection.UpdateOneAsync(filter & filters.Not(References), update.Set(f => f.State, ProjectionFutureMongo.ParkedState), options);
        }
    }

    /// <inheritdoc/>
    public async Task Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at)
    {
        var ids = futureIds.ToArray();
        if (ids.Length == 0)
        {
            return;
        }

        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.In(f => f.Id, ids));

        var update = Builders<ProjectionFutureMongo>.Update
            .Unset(f => f.ParkedAt)
            .Unset(f => f.ParkReason)
            .Set(f => f.Created, at);

        var filters = Builders<ProjectionFutureMongo>.Filter;
        await _collection.UpdateManyAsync(
            filter & filters.Eq(f => f.State, ProjectionFutureMongo.ParkedReferenceState),
            update.Set(f => f.State, ProjectionFutureMongo.PendingReferenceState));
        await _collection.UpdateManyAsync(filter & filters.Eq(f => f.State, ProjectionFutureMongo.ParkedState), update.Unset(f => f.State));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedProjectionFuture>> GetParked(ProjectionId projectionId, int skip, int take)
    {
        // MongoDB treats a limit of zero as no limit.
        if (take <= 0)
        {
            return [];
        }

        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Parked);

        var documents = await _collection
            .Find(filter)
            .SortBy(f => f.Id)
            .Skip(skip)
            .Limit(take)
            .ToListAsync();

        return documents
            .Select(document => new ParkedProjectionFuture(
                document.ToKernel(jsonSerializerOptions),
                new ParkReason(document.ParkReason ?? string.Empty),
                document.ParkedAt ?? document.Created))
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task<int> CountParked(ProjectionId projectionId)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Parked);

        return (int)await _collection.CountDocumentsAsync(filter);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedFutureReference>> GetParkedIdsForEvent(ProjectionId projectionId, EventSequenceNumber sequenceNumber)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Event.EventSequenceId, sequenceNumber),
            Parked);

        var documents = await _collection.Find(filter).ToListAsync();
        return documents
            .Select(document => new ParkedFutureReference(document.Id, new Concepts.Events.EventType(document.Event.EventType.Id, document.Event.EventType.Generation)))
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Concepts.Projections.ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey)
    {
        await EnsureIndexes();
        var filters = Builders<ProjectionFutureMongo>.Filter;
        var filter = filters.Eq(f => f.ProjectionId, projectionId) &
            filters.Eq(f => f.ParentPath, parentPath.Path) &
            filters.In(f => f.CanonicalParentKey, [canonicalKey, null]) &
            Pending;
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
