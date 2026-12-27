// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.given;

/// <summary>
/// Holds the next single-document update, after it has been converted, until the spec releases it.
/// </summary>
/// <param name="inner">The <see cref="ISinkWrites"/> that executes the writes.</param>
public class held_writes(ISinkWrites inner) : ISinkWrites
{
    TaskCompletionSource? _held;
    TaskCompletionSource? _release;

    public int? MaxBatchSize => inner.MaxBatchSize;

    public bool IsInBatch => inner.IsInBatch;

    public Task HoldNext()
    {
        _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        return _held.Task;
    }

    public void Release() => _release!.SetResult();

    public Task<T> InBatch<T>(Func<Task<T>> work) => inner.InBatch(work);

    public void AfterCommit(Action change) => inner.AfterCommit(change);

    public async Task<UpdateResult> UpdateOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options)
    {
        if (_held?.TrySetResult() == true)
        {
            await _release!.Task;
        }

        return await inner.UpdateOne(collection, filter, update, options);
    }

    public Task<UpdateResult> UpdateMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options) =>
        inner.UpdateMany(collection, filter, update, options);

    public Task<DeleteResult> DeleteOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        inner.DeleteOne(collection, filter);

    public Task<DeleteResult> DeleteMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        inner.DeleteMany(collection, filter);

    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, CancellationToken cancellationToken) =>
        inner.BulkWrite(collection, requests, cancellationToken);

    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, IReadOnlySet<WriteModel<BsonDocument>>? guardedUpserts, CancellationToken cancellationToken) =>
        inner.BulkWrite(collection, requests, guardedUpserts, cancellationToken);
}
