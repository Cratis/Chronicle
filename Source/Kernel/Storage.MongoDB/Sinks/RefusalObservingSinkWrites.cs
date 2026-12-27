// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents an <see cref="ISinkWrites"/> that reports writes the server refused for a possible time format difference.
/// </summary>
/// <param name="writes">The <see cref="ISinkWrites"/> making the writes.</param>
/// <param name="onRefused">Called with the name of the collection that refused a write.</param>
/// <remarks>Failures reach the caller unchanged; nothing is retried here.</remarks>
internal sealed class RefusalObservingSinkWrites(ISinkWrites writes, Action<string> onRefused) : ISinkWrites
{
    /// <inheritdoc/>
    public int? MaxBatchSize => writes.MaxBatchSize;

    /// <inheritdoc/>
    public bool IsInBatch => writes.IsInBatch;

    /// <inheritdoc/>
    bool ISinkWrites.HasActiveTransaction => writes.HasActiveTransaction;

    /// <inheritdoc/>
    public Task<T> InBatch<T>(Func<Task<T>> work) => writes.InBatch(work);

    /// <inheritdoc/>
    public void AfterCommit(Action change) => writes.AfterCommit(change);

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options) =>
        Observe(collection, () => writes.UpdateOne(collection, filter, update, options));

    /// <inheritdoc/>
    public Task<BsonDocument?> FindOneAndUpdate(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, FindOneAndUpdateOptions<BsonDocument> options) =>
        Observe(collection, () => writes.FindOneAndUpdate(collection, filter, update, options));

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options) =>
        Observe(collection, () => writes.UpdateMany(collection, filter, update, options));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        Observe(collection, () => writes.DeleteOne(collection, filter));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        writes.DeleteMany(collection, filter);

    /// <inheritdoc/>
    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, CancellationToken cancellationToken) =>
        Observe(collection, async () =>
        {
            await writes.BulkWrite(collection, requests, cancellationToken);
            return true;
        });

    /// <inheritdoc/>
    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, IReadOnlySet<WriteModel<BsonDocument>>? guardedUpserts, CancellationToken cancellationToken) =>
        Observe(collection, async () =>
        {
            await writes.BulkWrite(collection, requests, guardedUpserts, cancellationToken);
            return true;
        });

    async Task<T> Observe<T>(IMongoCollection<BsonDocument> collection, Func<Task<T>> write)
    {
        try
        {
            return await write();
        }
        catch (Exception exception) when (TimeFormatRefusal.IsRefusal(exception))
        {
            onRefused(collection.CollectionNamespace.CollectionName);
            throw;
        }
    }
}
