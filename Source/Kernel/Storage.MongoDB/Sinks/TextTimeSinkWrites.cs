// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents an unfenced <see cref="ISinkWrites"/> for a container that holds times of day as text.
/// </summary>
/// <remarks>
/// Every update and replacement bypasses the validator of the container, and like every delete of a single document it hints
/// the reserved index only such a container has, so the server refuses it in any other container. The options and write models it is given are changed in place: the sink
/// recognizes bulk models by reference, both for guarded upserts and when it resumes after a failure.
/// </remarks>
internal sealed class TextTimeSinkWrites : ISinkWrites
{
    /// <summary>
    /// The most documents one update of many documents names.
    /// </summary>
    internal const int MaxIdentifiersInUpdate = 1000;

    /// <inheritdoc/>
    public int? MaxBatchSize => null;

    /// <inheritdoc/>
    public bool IsInBatch => false;

    /// <inheritdoc/>
    public Task<T> InBatch<T>(Func<Task<T>> work) => work();

    /// <inheritdoc/>
    public void AfterCommit(Action change) => change();

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options) =>
        collection.UpdateOneAsync(filter, update, Prepare(options));

    /// <inheritdoc/>
    public async Task<BsonDocument?> FindOneAndUpdate(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, FindOneAndUpdateOptions<BsonDocument> options)
    {
        options.Hint = TextTimeContainer.IndexName;
        options.BypassDocumentValidation = true;
        return await collection.FindOneAndUpdateAsync(filter, update, options);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Hinting the container index for a condition on another property would read every document. The matches are found first,
    /// with whatever index the server chooses, and then updated by identifier. The condition is part of every update, so a
    /// document that no longer matches is left alone. The matches are looked up again until no new one is found, so a document
    /// that starts to match while the others are updated is not missed. No document is updated twice, because an update can add
    /// a child. A document that stops matching before its update and matches again before the next look is therefore left out.
    /// </remarks>
    public async Task<UpdateResult> UpdateMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options)
    {
        Prepare(options);

        // A secondary, or a majority that is behind, may not have what was just written.
        var matches = collection.WithReadPreference(ReadPreference.Primary).WithReadConcern(ReadConcern.Local);
        var seen = new HashSet<BsonValue>();
        var found = (await FindIdentifiers(matches, filter)).FindAll(seen.Add);
        if (found.Count == 0)
        {
            // Nothing to update, but the server still has to refuse a container without the index. No document has this identifier.
            return await collection.UpdateManyAsync(filter & Builders<BsonDocument>.Filter.Eq("_id", BsonMinKey.Value), update, options);
        }

        var matchedCount = 0L;
        var modifiedCount = 0L;
        while (found.Count > 0)
        {
            foreach (var identifiers in found.Chunk(MaxIdentifiersInUpdate))
            {
                var result = await collection.UpdateManyAsync(filter & Builders<BsonDocument>.Filter.In("_id", identifiers), update, options);
                if (!result.IsAcknowledged) continue;

                matchedCount += result.MatchedCount;
                if (result.IsModifiedCountAvailable) modifiedCount += result.ModifiedCount;
            }

            found = (await FindIdentifiers(matches, filter)).FindAll(seen.Add);
        }

        return new UpdateResult.Acknowledged(matchedCount, modifiedCount, null);
    }

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        collection.DeleteOneAsync(filter, new DeleteOptions { Hint = TextTimeContainer.IndexName });

    /// <inheritdoc/>
    /// <remarks>Used to empty a container, which is right in either format, so it hints nothing.</remarks>
    public Task<DeleteResult> DeleteMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        collection.DeleteManyAsync(filter);

    /// <inheritdoc/>
    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, CancellationToken cancellationToken) =>
        BulkWrite(collection, requests, null, cancellationToken);

    /// <inheritdoc/>
    public async Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, IReadOnlySet<WriteModel<BsonDocument>>? guardedUpserts, CancellationToken cancellationToken)
    {
        foreach (var request in requests)
        {
            HintContainerIndex(request);
        }

        var options = new BulkWriteOptions { BypassDocumentValidation = true };
        var remaining = requests.ToArray();
        while (remaining.Length > 0)
        {
            try
            {
                await collection.BulkWriteAsync(remaining, options, cancellationToken);
                return;
            }
            catch (MongoBulkWriteException<BsonDocument> exception) when (UnfencedSinkWrites.IsRejectedGuardedUpsert(exception, remaining, guardedUpserts))
            {
                remaining = remaining.Skip(exception.WriteErrors[0].Index + 1).ToArray();
            }
        }
    }

    static UpdateOptions Prepare(UpdateOptions options)
    {
        options.Hint = TextTimeContainer.IndexName;
        options.BypassDocumentValidation = true;
        return options;
    }

    static void HintContainerIndex(WriteModel<BsonDocument> request)
    {
        switch (request)
        {
            case UpdateOneModel<BsonDocument> update:
                update.Hint = TextTimeContainer.IndexName;
                break;
            case UpdateManyModel<BsonDocument> update:
                update.Hint = TextTimeContainer.IndexName;
                break;
            case ReplaceOneModel<BsonDocument> replace:
                replace.Hint = TextTimeContainer.IndexName;
                break;
            case DeleteOneModel<BsonDocument> delete:
                delete.Hint = TextTimeContainer.IndexName;
                break;
            case DeleteManyModel<BsonDocument> delete:
                delete.Hint = TextTimeContainer.IndexName;
                break;
            default:
                throw new WriteNotSupportedInTextTimeContainer(request.ModelType);
        }
    }

    static async Task<List<BsonValue>> FindIdentifiers(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter)
    {
        using var cursor = await collection.FindAsync(
            filter,
            new FindOptions<BsonDocument, BsonDocument> { Projection = Builders<BsonDocument>.Projection.Include("_id") });
        return (await cursor.ToListAsync()).ConvertAll(document => document["_id"]);
    }
}
