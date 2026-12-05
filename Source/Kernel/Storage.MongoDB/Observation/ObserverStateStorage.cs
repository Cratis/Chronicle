// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Driver;
using EventSequenceNumber = Cratis.Chronicle.Concepts.Events.EventSequenceNumber;

namespace Cratis.Chronicle.Storage.MongoDB.Observation;

/// <summary>
/// Represents an implementation of <see cref="IObserverStateStorage"/> for MongoDB.
/// </summary>
/// <param name="namespaceDatabase"><see cref="IEventStoreNamespaceDatabase"/>.</param>
public class ObserverStateStorage(IEventStoreNamespaceDatabase namespaceDatabase) : IObserverStateStorage
{
    readonly Lazy<MetricInstrument<long, CounterMetricRecorder<long>>>? _directWrites;

    ObserverStateStorage(IEventStoreNamespaceDatabase namespaceDatabase, Lazy<MetricInstrument<long, CounterMetricRecorder<long>>>? directWrites)
        : this(namespaceDatabase) => _directWrites = directWrites;

    IMongoCollection<ObserverState> _collection => namespaceDatabase.GetObserverStateCollection();

    IMongoCollection<ObserverPartitionCounts> _handledCountsCollection => namespaceDatabase.GetCollection<ObserverPartitionCounts>(WellKnownCollectionNames.ObserverHandledCounts);

    IMongoCollection<FailedPartition> _failedPartitionsCollection => namespaceDatabase.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions);

    /// <inheritdoc/>
    public ISubject<IEnumerable<Chronicle.Storage.Observation.ObserverState>> ObserveAll() =>
        Subject.Create<IEnumerable<Chronicle.Storage.Observation.ObserverState>>(
            System.Reactive.Observer.Create<IEnumerable<Chronicle.Storage.Observation.ObserverState>>(_ => { }),
            Observable.Defer(() => _collection.Observe().Select(observers => observers.ToKernel())));

    /// <inheritdoc/>
    public async Task<Chronicle.Storage.Observation.ObserverState> Get(ObserverId observerId)
    {
        var state = await _collection.Find(_ => _.Id == observerId).FirstOrDefaultAsync().ConfigureAwait(false);
        if (state is null)
        {
            return new Chronicle.Storage.Observation.ObserverState();
        }

        var counts = await GetFailedPartitionCounts(Builders<FailedPartition>.Filter.Eq(_ => _.ObserverId, state.Id)).ConfigureAwait(false);
        state.FailedPartitionCount = counts.GetValueOrDefault(state.Id);

        if (state.HandledEventCountPerPartition.Count > 0)
        {
            await SplitLegacyPerPartitionCounts(observerId, state.HandledEventCountPerPartition).ConfigureAwait(false);
        }

        return state.ToKernel();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Chronicle.Storage.Observation.ObserverState>> GetAll()
    {
        var states = await _collection.Find(Builders<ObserverState>.Filter.Empty).ToListAsync().ConfigureAwait(false);
        if (states.Count == 0) return [];

        var filter = Builders<FailedPartition>.Filter.In(_ => _.ObserverId, states.Select(_ => _.Id));
        var counts = await GetFailedPartitionCounts(filter).ConfigureAwait(false);
        foreach (var state in states)
        {
            state.FailedPartitionCount = counts.GetValueOrDefault(state.Id);
        }

        return states.ToKernel();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ObserverId>> GetRetired(IEnumerable<ObserverId> observerIds)
    {
        var ids = observerIds.Distinct().ToArray();
        if (ids.Length == 0) return [];

        var filter = Builders<ObserverState>.Filter.In(state => state.Id, ids) &
            Builders<ObserverState>.Filter.Eq(state => state.AlertDisposition, AlertDisposition.Retired);

        return await _collection.Find(filter).Project(state => state.Id).ToListAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Writes a targeted <c language="csharp">$set</c> of the observer-owned fields rather than replacing the whole document, so
    /// fields the observer state does not own — such as legacy per-partition counts that are still awaiting
    /// migration on the next load — are left untouched instead of being wiped by a full replace.
    /// </remarks>
    public async Task<bool> Save(Chronicle.Storage.Observation.ObserverState state, EventSequenceId owner)
    {
        var document = state.ToMongoDB();
        var update = Builders<ObserverState>.Update
            .Set(_ => _.Owner, owner)
            .Set(_ => _.PartitionClaims, document.PartitionClaims)
            .Set(_ => _.ObserverWideClaim, document.ObserverWideClaim)
            .Set(_ => _.OwnershipRevision, document.OwnershipRevision)
            .Set(_ => _.AlertLifecycleId, document.AlertLifecycleId)
            .Set(_ => _.AlertRevision, document.AlertRevision)
            .Set(_ => _.DeliveryFences, document.DeliveryFences)
            .Set(_ => _.AlertDisposition, document.AlertDisposition)
            .Set(_ => _.QuarantineEpisodeId, document.QuarantineEpisodeId)
            .Set(_ => _.WebhookProbe, document.WebhookProbe)
            .Set(_ => _.LastHandledEventSequenceNumber, document.LastHandledEventSequenceNumber)
            .Set(_ => _.NextEventSequenceNumber, document.NextEventSequenceNumber)
            .Set(_ => _.TailEventSequenceNumber, document.TailEventSequenceNumber)
            .Set(_ => _.RunningState, document.RunningState)
            .Set(_ => _.ReplayingPartitions, document.ReplayingPartitions)
            .Set(_ => _.CatchingUpPartitions, document.CatchingUpPartitions)
            .Set(_ => _.InFlightPartitions, document.InFlightPartitions)
            .Set(_ => _.FailedPartitionCount, document.FailedPartitionCount)
            .Set(_ => _.IsReplaying, document.IsReplaying)
            .Set(_ => _.SubscribesToAllEvents, document.SubscribesToAllEvents)
            .Set(_ => _.HandledEventCount, document.HandledEventCount)
            .Set(_ => _.HandledEventCountPerEventType, document.HandledEventCountPerEventType);

        if (document.Initialization is not null)
        {
            update = update.Set(_ => _.Initialization, document.Initialization);
        }

        // The subscription is the observer's own to set and clear, so an absent one clears the stored one. It is a $set
        // of null rather than an $unset because the type-set guard below renders only $set operators into a pipeline.
        update = update.Set(_ => _.DurableSubscription, document.DurableSubscription);

        if (document.TypeSetControl is not null)
        {
            update = ObserverTypeSetControlUpdate.Guard(update, document.TypeSetControl);
        }

        var filter = Builders<ObserverState>.Filter.Eq(_ => _.Id, state.Identifier) &
            (Builders<ObserverState>.Filter.Eq(_ => _.Owner, owner) | Builders<ObserverState>.Filter.Eq(_ => _.Owner, null));
        try
        {
            var result = await _collection.UpdateOneAsync(filter, update, new UpdateOptions { IsUpsert = true }).ConfigureAwait(false);
            return result.MatchedCount > 0 || result.UpsertedId is not null;
        }
        catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // A matching owner may have won the first insert. Retry the guarded update without
            // upserting so a different owner's row remains untouched.
            var result = await _collection.UpdateOneAsync(filter, update).ConfigureAwait(false);
            return result.MatchedCount > 0;
        }
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset?> GetRunningStateChangedAt(ObserverId observerId)
    {
        return await _collection
            .Find(_ => _.Id == observerId)
            .Project(_ => _.RunningStateChangedAt)
            .FirstOrDefaultAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetRunningStatesChangedAt()
    {
        var known = await _collection
            .Find(Builders<ObserverState>.Filter.Ne(_ => _.RunningStateChangedAt, null))
            .Project(_ => new { _.Id, _.RunningStateChangedAt })
            .ToListAsync().ConfigureAwait(false);
        return known.ToDictionary(_ => _.Id, _ => _.RunningStateChangedAt!.Value);
    }

    /// <inheritdoc/>
    public async Task<bool> SaveRunningStateChangedAt(ObserverId observerId, DateTimeOffset? runningStateChangedAt, EventSequenceId owner)
    {
        var filter = Builders<ObserverState>.Filter.Eq(_ => _.Id, observerId) &
            (Builders<ObserverState>.Filter.Eq(_ => _.Owner, owner) | Builders<ObserverState>.Filter.Eq(_ => _.Owner, null));
        var update = runningStateChangedAt is null
            ? Builders<ObserverState>.Update.Unset(_ => _.RunningStateChangedAt)
            : Builders<ObserverState>.Update.Set(_ => _.RunningStateChangedAt, runningStateChangedAt);
        var result = await _collection.UpdateOneAsync(filter, update).ConfigureAwait(false);
        RecordDirectWrite(result, "running_state_changed_at");
        return result.MatchedCount > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> SaveLastSeenAt(ObserverId observerId, DateTimeOffset lastSeenAt, EventSequenceId owner)
    {
        var filter = Builders<ObserverState>.Filter.Eq(_ => _.Id, observerId) &
            (Builders<ObserverState>.Filter.Eq(_ => _.Owner, owner) | Builders<ObserverState>.Filter.Eq(_ => _.Owner, null));
        var result = await _collection.UpdateOneAsync(filter, Builders<ObserverState>.Update.Set(_ => _.LastSeenAt, lastSeenAt)).ConfigureAwait(false);
        RecordDirectWrite(result, "last_seen");
        return result.MatchedCount > 0;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetLastSeenAt(IEnumerable<ObserverId> observerIds, DateTimeOffset startedAt)
    {
        var ids = observerIds.Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<ObserverId, DateTimeOffset>();

        // A null filter also matches a missing field, and the update only fills it, so the earliest recorded time wins a race.
        var result = await _collection.UpdateManyAsync(
            Builders<ObserverState>.Filter.In(_ => _.Id, ids) & Builders<ObserverState>.Filter.Eq(_ => _.LastSeenAt, null),
            Builders<ObserverState>.Update.Set(_ => _.LastSeenAt, startedAt)).ConfigureAwait(false);
        RecordDirectWrite(result, "last_seen");

        var known = await _collection
            .Find(Builders<ObserverState>.Filter.In(_ => _.Id, ids) & Builders<ObserverState>.Filter.Ne(_ => _.LastSeenAt, null))
            .Project(_ => new { _.Id, _.LastSeenAt })
            .ToListAsync().ConfigureAwait(false);
        return known.ToDictionary(_ => _.Id, _ => _.LastSeenAt!.Value);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, ObserverDurableSubscription>> GetDurableSubscriptions(EventSequenceId owner)
    {
        var filter = Builders<ObserverState>.Filter.Eq(_ => _.Owner, owner) &
            Builders<ObserverState>.Filter.Ne(_ => _.DurableSubscription, null);
        var recorded = await _collection
            .Find(filter)
            .Project(_ => new { _.Id, _.DurableSubscription })
            .ToListAsync().ConfigureAwait(false);
        return recorded.ToDictionary(_ => _.Id, _ => _.DurableSubscription!);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, EventSequenceNumber>> GetNextEventSequenceNumbers(EventSequenceId owner)
    {
        var filter = Builders<ObserverState>.Filter.Eq(_ => _.Owner, owner) &
            Builders<ObserverState>.Filter.Ne(_ => _.DurableSubscription, null);
        var recorded = await _collection
            .Find(filter)
            .Project(_ => new { _.Id, _.NextEventSequenceNumber })
            .ToListAsync().ConfigureAwait(false);
        return recorded.ToDictionary(_ => _.Id, _ => _.NextEventSequenceNumber);
    }

    /// <inheritdoc/>
    public async Task ClaimOwnership(ObserverId observerId, EventSequenceId owner)
    {
        var result = await _collection.UpdateOneAsync(_ => _.Id == observerId, Builders<ObserverState>.Update.Set(_ => _.Owner, owner)).ConfigureAwait(false);
        RecordDirectWrite(result, "ownership_claim");
    }

    /// <inheritdoc/>
    public async Task Delete(ObserverId observerId) =>
        await _collection.DeleteOneAsync(os => os.Id == observerId).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task Rename(ObserverId currentId, ObserverId newId)
    {
        if (currentId == newId) return;
        var state = await _collection.Find(os => os.Id == currentId).FirstOrDefaultAsync();
        if (state is null) return;

        state.Id = newId;
        WriteModel<ObserverState>[] writes =
        [
            new InsertOneModel<ObserverState>(state),
            new DeleteOneModel<ObserverState>(Builders<ObserverState>.Filter.Eq(os => os.Id, currentId))
        ];
        await _collection.BulkWriteAsync(writes, new BulkWriteOptions { IsOrdered = true });
    }

    /// <summary>Creates namespace storage instances that share a single direct-write counter.</summary>
    /// <param name="metrics">The shared Chronicle metric set, if configured.</param>
    /// <returns>The factory for namespace observer state storage.</returns>
    internal static Func<IEventStoreNamespaceDatabase, IObserverStateStorage> CreateFactory(MetricSet? metrics)
    {
        Lazy<MetricInstrument<long, CounterMetricRecorder<long>>>? directWrites = metrics is null
            ? null
            : new(() => metrics.Counter<long>(
                WellKnownMetricNames.ObserverStateDirectWrites,
                WellKnownMetricNames.ObserverStateDirectWritesUnit,
                "Number of direct MongoDB updates to observer state that matched a document",
                WellKnownTelemetryAttributes.ObserverStateWriteKind));
        return database => new ObserverStateStorage(database, directWrites);
    }

    /// <summary>
    /// Counts failed partitions on the server without returning the partition documents.
    /// </summary>
    /// <param name="filter">The observer IDs to count partitions for.</param>
    /// <returns>The number of failed partitions for each matching observer.</returns>
    async Task<Dictionary<ObserverId, int>> GetFailedPartitionCounts(FilterDefinition<FailedPartition> filter)
    {
        var counts = await _failedPartitionsCollection.Aggregate()
            .Match(filter)
            .Group(_ => _.ObserverId, group => new { ObserverId = group.Key, Count = group.Sum(_ => 1) })
            .ToListAsync().ConfigureAwait(false);
        return counts.ToDictionary(_ => _.ObserverId, _ => _.Count);
    }

    void RecordDirectWrite(UpdateResult result, string kind)
    {
        try
        {
            if (result.IsAcknowledged && result.MatchedCount > 0)
            {
                _directWrites?.Value.Record(1, kind);
            }
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // An observation failure must not change the storage result.
        }
    }

    async Task SplitLegacyPerPartitionCounts(ObserverId observerId, IDictionary<string, IDictionary<string, ulong>> legacyCounts)
    {
        var writes = legacyCounts.Select(partitionEntry =>
        {
            var id = new ObserverPartitionCountsId(observerId, partitionEntry.Key);
            var document = new ObserverPartitionCounts
            {
                Id = id,
                Counts = partitionEntry.Value.ToDictionary(_ => _.Key, _ => (long)_.Value)
            };

            return new ReplaceOneModel<ObserverPartitionCounts>(
                Builders<ObserverPartitionCounts>.Filter.Eq(_ => _.Id, id),
                document)
            {
                IsUpsert = true
            };
        }).ToArray();

        if (writes.Length > 0)
        {
            await _handledCountsCollection.BulkWriteAsync(writes).ConfigureAwait(false);
        }

        var result = await _collection.UpdateOneAsync(
            _ => _.Id == observerId,
            Builders<ObserverState>.Update.Unset(_ => _.HandledEventCountPerPartition)).ConfigureAwait(false);
        RecordDirectWrite(result, "legacy_field_removal");
    }
}
