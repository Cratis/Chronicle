// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences;

public partial class EventSequenceStorage : IEffectReceiptStorage
{
    /// <summary>
    /// The number of attempts an effect receipt or batch transaction gets when MongoDB reports a transient transaction error.
    /// </summary>
    internal const int EffectReceiptTransactionAttempts = 5;

    static readonly FenceRetryPolicy _receiptTransactionRetries = new(EffectReceiptTransactionAttempts, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(5));

    IMongoCollection<BsonDocument> ReceiptCollection => _collection.Database.GetCollection<BsonDocument>(WellKnownCollectionNames.EffectReceipts);

    /// <inheritdoc/>
    public async Task<EffectReceipt?> GetEffectReceipt(string id)
    {
        var document = await ReceiptCollection
            .WithReadConcern(ReadConcern.Majority)
            .WithReadPreference(ReadPreference.Primary)
            .Find(new BsonDocument("_id", id)).SingleOrDefaultAsync();
        return document is null ? null : JsonSerializer.Deserialize<EffectReceipt>(document["data"].AsString);
    }

    /// <inheritdoc/>
    public Task<IEnumerable<EffectReceipt>> GetEffectReceipts(OccurrenceId occurrenceId) => GetEffectReceiptsForOccurrences([occurrenceId]);

    /// <inheritdoc/>
    public async Task<IEnumerable<EffectReceipt>> GetEffectReceiptsForOccurrences(IEnumerable<OccurrenceId> occurrenceIds)
    {
        var ids = occurrenceIds.Select(id => id.Value).Distinct().ToArray();
        var documents = await ReceiptCollection.Find(Builders<BsonDocument>.Filter.In("occurrenceId", ids)).ToListAsync();

        return documents.Select(document => JsonSerializer.Deserialize<EffectReceipt>(document["data"].AsString)!).ToArray();
    }

    /// <inheritdoc/>
    public async Task<bool> HasAppendedEffectReceiptCovering(IReadOnlyDictionary<EventSequenceId, ulong[]> selected)
    {
        using var cursor = await ReceiptCollection
            .WithReadConcern(ReadConcern.Majority)
            .WithReadPreference(ReadPreference.Primary)
            .Find(FilterDefinition<BsonDocument>.Empty).ToCursorAsync();
        while (await cursor.MoveNextAsync())
        {
            foreach (var document in cursor.Current)
            {
                var receipt = JsonSerializer.Deserialize<EffectReceipt>(document["data"].AsString) ?? throw new InvalidEffectReceipt("The stored effect receipt is missing.");
                if (receipt.CoversAny(selected))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public async Task<EffectReceiptWriteResult> AppendManyWithEffectReceipt(IEnumerable<EventToAppendToStorage> events, EffectReceipt receipt)
    {
        if (await GetEffectReceipt(receipt.Id) is not null)
        {
            return EffectReceiptWriteResult.AlreadyRecorded;
        }

        var batch = events.ToArray();
        EffectReceiptValidation.Validate(batch, receipt, eventSequenceId);
        var documents = new List<Event>();
        foreach (var item in batch)
        {
            documents.Add(await ReceiptEvent(item));
        }

        var started = Stopwatch.GetTimestamp();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await WriteReceiptTransaction(documents, receipt);
            }
            catch (MongoException error) when (IsRetryableTransient(error))
            {
                if (attempt >= EffectReceiptTransactionAttempts || Stopwatch.GetElapsedTime(started) >= _receiptTransactionRetries.Deadline)
                {
                    logger.EffectReceiptTransactionRetriesExhausted(eventStore, @namespace, eventSequenceId, receipt.Id, attempt, error);
                    return EffectReceiptWriteResult.TransactionConflicted;
                }

                logger.RetryingTransientEffectReceiptTransaction(eventStore, @namespace, eventSequenceId, receipt.Id, attempt, EffectReceiptTransactionAttempts, error);
                await Task.Delay(_receiptTransactionRetries.BackoffFor(attempt));
            }
        }
    }

    static bool IsRetryableTransient(MongoException error) =>
        error.HasErrorLabel(FenceRetryPolicy.TransientTransactionError) && !error.HasErrorLabel(FenceRetryPolicy.UnknownTransactionCommitResult);

    static async Task AbortReceiptTransaction(IClientSessionHandle session)
    {
        if (session.IsInTransaction)
        {
            await session.AbortTransactionAsync();
        }
    }

    async Task<EffectReceiptWriteResult> WriteReceiptTransaction(List<Event> documents, EffectReceipt receipt)
    {
        using var admission = database.Client.Admit();
        using var session = await database.Client.StartSessionAsync();
        var insertingEvents = false;
        try
        {
            session.StartTransaction(EventDataConsistency.ResolveTransaction(database.Client.Settings));

            // Insert the receipt first to contend on its identity even when the event slots differ.
            await ReceiptCollection.InsertOneAsync(session, new BsonDocument { { "_id", receipt.Id }, { "occurrenceId", receipt.Lease.OccurrenceId.Value }, { "data", JsonSerializer.Serialize(receipt) } });
            if (documents.Count > 0)
            {
                insertingEvents = true;
                await _collection.InsertManyAsync(session, documents);
                insertingEvents = false;
            }

            await session.CommitTransactionAsync();
            return EffectReceiptWriteResult.Written;
        }
        catch (MongoException error) when (error.HasErrorLabel(FenceRetryPolicy.UnknownTransactionCommitResult))
        {
            // Never guess whether the commit succeeded; the next receipt lookup settles it.
            throw;
        }
        catch (MongoException error) when (error.HasErrorLabel(FenceRetryPolicy.TransientTransactionError))
        {
            await AbortReceiptTransaction(session);
            throw;
        }
        catch (MongoException error) when (SequenceNumberCollisions.IsDefinitiveDuplicateKey(error))
        {
            await AbortReceiptTransaction(session);
            if (await GetEffectReceipt(receipt.Id) is not null)
            {
                return EffectReceiptWriteResult.AlreadyRecorded;
            }

            if (insertingEvents && SequenceNumberCollisions.IsSequenceNumberCollision(error))
            {
                return EffectReceiptWriteResult.DuplicateEventSequenceNumber;
            }

            throw;
        }
        catch
        {
            await AbortReceiptTransaction(session);
            throw;
        }
    }

    async Task<Event> ReceiptEvent(EventToAppendToStorage item)
    {
        var content = new Dictionary<string, BsonDocument>();
        foreach (var (generation, value) in item.GenerationalContent)
        {
            var schema = await eventTypesStorage.GetFor(item.EventType.Id, generation);
            content[generation.ToString()] = SerializeContent(value, schema.Schema);
        }

        return new Event(item.SequenceNumber, item.CorrelationId, item.Causation.Select(StoredTimestamps.Normalize).ToArray(), item.CausedByChain.ToArray(), item.EventType.Id, StoredTimestamps.Normalize(item.Occurred), item.EventSourceType, item.EventSourceId, item.EventStreamType, item.EventStreamId, item.Tags.Select(tag => tag.Value).ToArray(), content, item.ContentHashes.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.Value), [], item.Subject?.IsSet == true ? item.Subject : null)
        {
            AppendedGeneration = item.EventType.Generation.Value,
            EventSource = item.EventSource.IsSet ? item.EventSource : null,
            NamedTags = item.NamedTags.Select(tag => new NamedTagDocument(tag.Name.Value, tag.Value)).ToArray()
        };
    }
}
