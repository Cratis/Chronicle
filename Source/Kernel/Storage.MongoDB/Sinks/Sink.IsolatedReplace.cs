// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

public partial class Sink
{
    readonly HashSet<WriteModel<BsonDocument>> _guardedBulkUpserts = [];
    bool _bulkHasGuardedWrites;

    /// <inheritdoc/>
    public bool SupportsIsolatedReplace => true;

    /// <inheritdoc/>
    public async Task<IsolatedReplaceResult> ReplaceIsolated(Key key, ExpandoObject? state, EventSequenceNumber watermark)
    {
        // The write goes to the read model itself, but what is evicted belongs to the container the sink routes to.
        var stateMode = await CaptureMode();
        var timeMode = await CapturePrimaryMode(createMissing: state is not null);

        // The container can change format between the two captures, and what is held then has the key of the later one.
        void Evict()
        {
            EvictBulkState(key, stateMode);
            if (timeMode.Format != stateMode.Format) EvictBulkState(key, timeMode);
        }

        // Flush accepted operations before replacing. Keep their outcome ledger for EndBulk, including
        // failures belonging to other keys. Evicting a cache alone would leave buffered Always writes alive.
        var drained = await DrainBulk();
        EvictDrainedCache(drained.Batches);
        var primary = collections.GetCollection(readModel.ContainerName);
        var id = Builders<BsonDocument>.Filter.Eq("_id", timeMode.Converter.ToBsonValue(key));
        var filter = Builders<BsonDocument>.Filter.And(id, AtOrBelowWatermark(watermark, timeMode));
        try
        {
            return await writes.InBatch(async () =>
            {
                if (state is null)
                {
                    var deleted = await timeMode.Writes.DeleteOne(primary, filter);
                    if (deleted.DeletedCount > 0 || !await primary.Find(id).AnyAsync())
                    {
                        writes.AfterCommit(Evict);
                        return IsolatedReplaceResult.Removed;
                    }
                    return IsolatedReplaceResult.Superseded;
                }

                var replacement = ToReplacement(key, state, timeMode);
                replacement[WellKnownProperties.LastHandledEventSequenceNumber] = timeMode.Converter.ToBsonValue(watermark);
                replacement[WellKnownProperties.ReadModelInstanceInitialized] = true;
                var operation = new ReplaceOneModel<BsonDocument>(filter, replacement) { IsUpsert = true };
                await timeMode.Writes.BulkWrite(primary, [operation], CancellationToken.None);
                writes.AfterCommit(Evict);
                return IsolatedReplaceResult.Replaced;
            });
        }
        catch (MongoBulkWriteException<BsonDocument> exception) when (
            exception.WriteConcernError is null && exception.WriteErrors.Count == 1 &&
            exception.WriteErrors[0].Category == ServerErrorCategory.DuplicateKey &&
            exception.WriteErrors[0].Message.Contains("index: _id_", StringComparison.Ordinal))
        {
            Evict();
            return IsolatedReplaceResult.Superseded;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> WouldMatchJoin(PropertyPath joinOnProperty, object joinValue, Key key, ExpandoObject instance)
    {
        var timeMode = await CaptureMode();
        var target = JoinFilterTarget.ForRoot(timeMode.Converter, joinOnProperty, joinValue, () => { });
        return !target.HasNoValue && target.Matches(ToReplacement(key, instance, timeMode));
    }

    static bool IsDuplicateId(MongoWriteException exception) =>
        exception.WriteError.Category == ServerErrorCategory.DuplicateKey &&
        exception.WriteError.Message.Contains("index: _id_", StringComparison.Ordinal);

    static FilterDefinition<BsonDocument> AtOrBelowWatermark(EventSequenceNumber watermark, SinkTimeMode timeMode) =>
        Builders<BsonDocument>.Filter.Or(
            Builders<BsonDocument>.Filter.Exists(WellKnownProperties.LastHandledEventSequenceNumber, false),
            Builders<BsonDocument>.Filter.Lte(WellKnownProperties.LastHandledEventSequenceNumber, timeMode.Converter.ToBsonValue(watermark)));

    BsonDocument ToReplacement(Key key, ExpandoObject state, SinkTimeMode timeMode)
    {
        var replacement = timeMode.ExpandoObjectConverter.ToBsonDocument(state, readModel.GetSchemaForLatestGeneration());
        replacement["_id"] = timeMode.Converter.ToBsonValue(key);
        return replacement;
    }

    async Task SettleGuardedBulkReads()
    {
        bool hasGuardedWrites;
        lock (_bulkLock)
        {
            hasGuardedWrites = _isBulkMode && _bulkHasGuardedWrites;

            // A rejection drops cached state, and a window that stopped queueing has none. MongoDB answers instead,
            // so what is still on its way there has to arrive first.
            var mustReachDatabase = HasUnfinishedWrites && (_readsMustSettle || (!_isBulkMode && _bulkWindowId is not null));
            if (!hasGuardedWrites && !mustReachDatabase) return;
        }

        var drained = await DrainBulk();
        if (hasGuardedWrites)
        {
            // Eviction alone would read past an accepted but still buffered write. Settle first so
            // the next fold sees accepted state, never an optimistic state the guard could reject.
            EvictDrainedCache(drained.Batches);
        }

        lock (_bulkLock)
        {
            if (!HasUnfinishedWrites) _readsMustSettle = false;
        }
    }

    void InvalidateGuardedBulkState(Key key, SinkTimeMode timeMode)
    {
        _bulkHasGuardedWrites = true;
        EvictBulkState(key, timeMode);
    }
}
