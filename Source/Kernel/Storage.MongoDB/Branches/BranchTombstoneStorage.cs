// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Branches;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchTombstoneStorage"/> for MongoDB.
/// </summary>
/// <param name="collection">The collection the tombstones are stored in, in the namespace's event store database.</param>
public class BranchTombstoneStorage(IMongoCollection<BsonDocument> collection) : IBranchTombstoneStorage
{
    /// <inheritdoc/>
    public async Task<bool> Contains(BranchSuffix suffix, ReadModelContainerName container, string key) =>
        await collection.Find(Builders<BsonDocument>.Filter.Eq("_id", Id(suffix, container, key))).AnyAsync();

    /// <inheritdoc/>
    public async Task<IReadOnlySet<string>> GetAll(BranchSuffix suffix, ReadModelContainerName container)
    {
        var documents = await collection.Find(ForContainer(suffix, container)).ToListAsync();
        return documents.Select(document => document["key"].AsString).ToHashSet(StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public Task Add(BranchSuffix suffix, ReadModelContainerName container, string key)
    {
        var id = Id(suffix, container, key);
        return collection.ReplaceOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", id),
            new BsonDocument
            {
                { "_id", id },
                { "suffix", suffix.Value },
                { "container", container.Value },
                { "key", key }
            },
            new ReplaceOptions { IsUpsert = true });
    }

    /// <inheritdoc/>
    public Task Remove(BranchSuffix suffix, ReadModelContainerName container, string key) =>
        collection.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", Id(suffix, container, key)));

    /// <inheritdoc/>
    public Task Clear(BranchSuffix suffix, ReadModelContainerName container) =>
        collection.DeleteManyAsync(ForContainer(suffix, container));

    static BsonDocument Id(BranchSuffix suffix, ReadModelContainerName container, string key) => new()
    {
        { "suffix", suffix.Value },
        { "container", container.Value },
        { "key", key }
    };

    static FilterDefinition<BsonDocument> ForContainer(BranchSuffix suffix, ReadModelContainerName container) =>
        Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("suffix", suffix.Value),
            Builders<BsonDocument>.Filter.Eq("container", container.Value));
}
