// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Forces the first claim upsert to miss a known existing destination without changing its _id.
/// MongoDB itself rejects the resulting insert, in the actual transaction for a fenced write.
/// </summary>
/// <param name="writes">The real write executor.</param>
internal sealed class DuplicateFirstClaimWrite(ISinkWrites writes) : ISinkWrites
{
    bool _first = true;

    /// <summary>Gets the server error from the forced upsert.</summary>
    public int? RejectionCode { get; private set; }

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
        writes.UpdateOne(collection, filter, update, options);

    /// <inheritdoc/>
    public async Task<BsonDocument?> FindOneAndUpdate(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, FindOneAndUpdateOptions<BsonDocument> options)
    {
        if (!_first)
        {
            return await writes.FindOneAndUpdate(collection, filter, update, options);
        }

        _first = false;
        options.IsUpsert.ShouldBeTrue();
        var miss = filter & Builders<BsonDocument>.Filter.Eq("forceFirstClaimUpsertToMiss", true);
        try
        {
            return await writes.FindOneAndUpdate(collection, miss, update, options);
        }
        catch (MongoCommandException error)
        {
            RejectionCode = error.Code;
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options) =>
        writes.UpdateMany(collection, filter, update, options);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) => writes.DeleteOne(collection, filter);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) => writes.DeleteMany(collection, filter);

    /// <inheritdoc/>
    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, CancellationToken cancellationToken) =>
        writes.BulkWrite(collection, requests, cancellationToken);

    /// <inheritdoc/>
    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, IReadOnlySet<WriteModel<BsonDocument>>? guardedUpserts, CancellationToken cancellationToken) =>
        writes.BulkWrite(collection, requests, guardedUpserts, cancellationToken);
}
