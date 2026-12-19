// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Branches;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchCatalogStorage"/> for MongoDB.
/// </summary>
/// <param name="collection">The collection the catalog is stored in, in the namespace's event store database.</param>
public class BranchCatalogStorage(IMongoCollection<BsonDocument> collection) : IBranchCatalogStorage
{
    static readonly BsonArray _openStatuses = [(int)BranchStatus.Active, (int)BranchStatus.Expiring, (int)BranchStatus.Expired];

    /// <inheritdoc/>
    public Task Save(BranchDescriptor branch)
    {
        var document = BranchCatalogDocument.Encode(branch);
        return collection.ReplaceOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", document["_id"]),
            document,
            new ReplaceOptions { IsUpsert = true });
    }

    /// <inheritdoc/>
    public Task Delete(BranchName name, BranchId id) =>
        collection.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", BranchCatalogDocument.Id(name, id)));

    /// <inheritdoc/>
    public async Task<BranchDescriptor?> Get(BranchName name, BranchId id)
    {
        var document = await collection.Find(Builders<BsonDocument>.Filter.Eq("_id", BranchCatalogDocument.Id(name, id))).FirstOrDefaultAsync();
        return document is null ? null : BranchCatalogDocument.Decode(document);
    }

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetOpen(BranchName name) =>
        Find(Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq(BranchCatalogDocument.NameKeyField, BranchCatalogDocument.NameKey(name)),
            Builders<BsonDocument>.Filter.In(BranchCatalogDocument.StatusField, _openStatuses)));

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetOpen() =>
        Find(Builders<BsonDocument>.Filter.In(BranchCatalogDocument.StatusField, _openStatuses));

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetAll() => Find(Builders<BsonDocument>.Filter.Empty);

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetStorageRemovalPending() =>
        Find(Builders<BsonDocument>.Filter.Eq(BranchCatalogDocument.StorageRemovalPendingField, true));

    /// <inheritdoc/>
    public Task ClearStorageRemovalPending(BranchName name, BranchId id, DateTimeOffset lastChanged) =>
        collection.UpdateOneAsync(
            Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("_id", BranchCatalogDocument.Id(name, id)),
                Builders<BsonDocument>.Filter.Eq(BranchCatalogDocument.StorageRemovalPendingField, true),
                Builders<BsonDocument>.Filter.Eq(BranchCatalogDocument.LastChangedField, BranchCatalogDocument.Timestamp(lastChanged))),
            Builders<BsonDocument>.Update.Set(BranchCatalogDocument.StorageRemovalPendingField, false));

    async Task<IEnumerable<BranchDescriptor>> Find(FilterDefinition<BsonDocument> filter)
    {
        var documents = await collection.Find(filter).ToListAsync();
        return [.. documents.Select(BranchCatalogDocument.Decode)];
    }
}
