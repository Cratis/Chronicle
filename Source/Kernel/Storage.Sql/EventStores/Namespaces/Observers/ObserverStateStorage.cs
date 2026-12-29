// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers;

/// <summary>
/// Represents an implementation of <see cref="IObserverStateStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The name of the event store.</param>
/// <param name="namespace">The name of the namespace.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
public class ObserverStateStorage(EventStoreName eventStore, EventStoreNamespaceName @namespace, IDatabase database) : IObserverStateStorage
{
    /// <inheritdoc/>
    public async Task<IEnumerable<Observation.ObserverState>> GetAll()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var observers = await scope.DbContext.Observers.ToListAsync();
        return observers.Select(observer => observer.ToKernel()).ToArray();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Polls the SQL rows and compares them structurally, including the running state timestamp column, so a
    /// timestamp-only write emits (#5483) and an unchanged poll does not. States are mapped only on emission.
    /// </remarks>
    public ISubject<IEnumerable<Observation.ObserverState>> ObserveAll() =>
        LiveQuery.Observe(GetAllRows, database, "observer-states", ObserverStateRowComparer.Instance, MapAll, WatchedTables.Of(() => database.Namespace(eventStore, @namespace), context => context.Observers));

    /// <inheritdoc/>
    public async Task<Observation.ObserverState> Get(ObserverId observerId) => (await GetVersioned(observerId)).State;

    /// <inheritdoc/>
    public async Task<VersionedObserverState> GetVersioned(ObserverId observerId)
    {
        var row = await ReadRow(observerId);
        return new(row?.ToKernel() ?? Observation.ObserverState.Empty, RevisionOf(row));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Observation.ObserverState>> GetAllWithoutProvisioning()
    {
        await using var scope = await database.ExistingNamespace(eventStore, @namespace);
        if (scope is null)
        {
            return [];
        }

        return (await scope.DbContext.Observers.AsNoTracking().ToListAsync()).Select(state => state.ToKernel());
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ObserverId>> GetRetired(IEnumerable<ObserverId> observerIds)
    {
        var ids = observerIds.Distinct().ToArray();
        if (ids.Length == 0) return [];

        await using var scope = await database.Namespace(eventStore, @namespace);

        return await scope.DbContext.Observers
            .Where(observer => ids.Contains(observer.Id) && observer.AlertDisposition == AlertDisposition.Retired)
            .Select(observer => observer.Id)
            .ToListAsync();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ObserverId>> GetDisconnected(IEnumerable<ObserverId> observerIds)
    {
        var ids = observerIds.Distinct().ToArray();
        if (ids.Length == 0) return [];

        await using var scope = await database.Namespace(eventStore, @namespace);

        return await scope.DbContext.Observers
            .Where(observer => ids.Contains(observer.Id) && observer.RunningState == ObserverRunningState.Disconnected)
            .Select(observer => observer.Id)
            .ToListAsync();
    }

    /// <inheritdoc/>
    public async Task<ObserverStateSaveResult> Save(
        Observation.ObserverState state,
        EventSequenceId owner,
        ObserverStateRevision expectedRevision)
    {
        if (state.Identifier is null || string.IsNullOrEmpty(state.Identifier.Value)) return ObserverStateSaveResult.Conflict;

        var proposed = ObserverStateRevision.New();
        await using var scope = await database.Namespace(eventStore, @namespace);
        var context = scope.DbContext;
        var existing = await context.Observers.AsTracking().FirstOrDefaultAsync(row => row.Id == state.Identifier);
        var refusal = Resolve(existing, owner, expectedRevision, proposed);
        if (refusal is not null) return refusal;

        var entity = state.ToSql();
        entity.Owner = owner.Value;
        entity.Revision = proposed.Value;
        StageSnapshot(context, entity, existing);
        var error = await SaveWithoutRetry(context);
        return error is null
            ? ObserverStateSaveResult.Saved(proposed)
            : await VerifySave(entity.Id, owner, (expectedRevision, proposed), error);
    }

    /// <inheritdoc/>
    public async Task ClaimOwnership(ObserverId observerId, EventSequenceId owner)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        await scope.DbContext.Observers.Where(observer => observer.Id == observerId)
            .ExecuteUpdateAsync(set => set.SetProperty(observer => observer.Owner, owner.Value));
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset?> GetRunningStateChangedAt(ObserverId observerId)
    {
        if (observerId is null || string.IsNullOrEmpty(observerId.Value))
        {
            return null;
        }

        await using var scope = await database.Namespace(eventStore, @namespace);
        var observerIdValue = observerId.Value;
        return await scope.DbContext.Observers
            .Where(observer => observer.Id == observerIdValue)
            .Select(observer => observer.RunningStateChangedAt)
            .FirstOrDefaultAsync();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetRunningStatesChangedAt()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var known = await scope.DbContext.Observers
            .Where(observer => observer.RunningStateChangedAt != null)
            .Select(observer => new { observer.Id, observer.RunningStateChangedAt })
            .ToListAsync();
        return known.ToDictionary(_ => _.Id, _ => _.RunningStateChangedAt!.Value);
    }

    /// <inheritdoc/>
    public async Task<bool> SaveRunningStateChangedAt(ObserverId observerId, DateTimeOffset? runningStateChangedAt, EventSequenceId owner)
    {
        if (observerId is null || string.IsNullOrEmpty(observerId.Value))
        {
            return false;
        }

        await using var scope = await database.Namespace(eventStore, @namespace);
        var observerIdValue = observerId.Value;
        var ownerValue = owner.Value;
        var updated = await scope.DbContext.Observers
            .Where(observer => observer.Id == observerIdValue && (observer.Owner == null || observer.Owner == ownerValue))
            .ExecuteUpdateAsync(set => set.SetProperty(observer => observer.RunningStateChangedAt, runningStateChangedAt));
        return updated > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> SaveLastSeenAt(ObserverId observerId, DateTimeOffset lastSeenAt, EventSequenceId owner)
    {
        if (observerId is null || string.IsNullOrEmpty(observerId.Value))
        {
            return false;
        }

        await using var scope = await database.Namespace(eventStore, @namespace);
        var observerIdValue = observerId.Value;
        var ownerValue = owner.Value;
        var updated = await scope.DbContext.Observers
            .Where(observer => observer.Id == observerIdValue && (observer.Owner == null || observer.Owner == ownerValue))
            .ExecuteUpdateAsync(set => set.SetProperty(observer => observer.LastSeenAt, lastSeenAt));
        return updated > 0;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetLastSeenAt(IEnumerable<ObserverId> observerIds, DateTimeOffset startedAt)
    {
        var ids = observerIds.Where(id => id is not null && !string.IsNullOrEmpty(id.Value)).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<ObserverId, DateTimeOffset>();
        }

        await using var scope = await database.Namespace(eventStore, @namespace);

        // The update only fills an absent value, so the earliest recorded time wins a race.
        await scope.DbContext.Observers
            .Where(observer => ids.Contains(observer.Id) && observer.LastSeenAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(observer => observer.LastSeenAt, startedAt));

        var known = await scope.DbContext.Observers
            .Where(observer => ids.Contains(observer.Id) && observer.LastSeenAt != null)
            .Select(observer => new { observer.Id, observer.LastSeenAt })
            .ToListAsync();
        return known.ToDictionary(_ => _.Id, _ => _.LastSeenAt!.Value);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, ObserverDurableSubscription>> GetDurableSubscriptions(EventSequenceId owner)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var ownerValue = owner.Value;
        var recorded = await scope.DbContext.Observers
            .Where(observer => observer.Owner == ownerValue && observer.DurableSubscription != null)
            .Select(observer => new { observer.Id, observer.DurableSubscription })
            .ToListAsync();
        return recorded.ToDictionary(
            _ => new ObserverId(_.Id),
            _ => JsonSerializer.Deserialize<ObserverDurableSubscription>(_.DurableSubscription!, ObserverStateJson.Options)!);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<ObserverId, EventSequenceNumber>> GetNextEventSequenceNumbers(EventSequenceId owner)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var ownerValue = owner.Value;
        var recorded = await scope.DbContext.Observers
            .Where(observer => observer.Owner == ownerValue && observer.DurableSubscription != null)
            .Select(observer => new { observer.Id, observer.NextEventSequenceNumber })
            .ToListAsync();
        return recorded.ToDictionary(_ => new ObserverId(_.Id), _ => new EventSequenceNumber(_.NextEventSequenceNumber));
    }

    /// <inheritdoc/>
    public async Task Delete(ObserverId observerId)
    {
        if (observerId is null || string.IsNullOrEmpty(observerId.Value))
        {
            return;
        }

        await using var scope = await database.Namespace(eventStore, @namespace);
        var observerIdValue = observerId.Value;
        var existing = await scope.DbContext.Observers.FirstOrDefaultAsync(observer => observer.Id == observerIdValue);
        if (existing is null)
        {
            return;
        }

        scope.DbContext.Observers.Remove(existing);
        await scope.DbContext.SaveChangesAsync();
    }

    /// <inheritdoc/>
    public async Task Rename(ObserverId currentId, ObserverId newId)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var existing = await scope.DbContext.Observers.FindAsync(currentId);
        if (existing is null || currentId == newId)
        {
            return;
        }

        var renamed = new ObserverState
        {
            Id = newId,
            Owner = existing.Owner,
            Revision = existing.Revision,
            PartitionClaims = existing.PartitionClaims,
            ObserverWideClaim = existing.ObserverWideClaim,
            OwnershipRevision = existing.OwnershipRevision,
            RunningStateChangedAt = existing.RunningStateChangedAt,
            LastSeenAt = existing.LastSeenAt,
            TypeSetControl = existing.TypeSetControl,
            Initialization = existing.Initialization,
            DeliveryFences = existing.DeliveryFences,
            InFlightPartitions = existing.InFlightPartitions,
            HeldBackDeliveries = existing.HeldBackDeliveries,
            WebhookRetirement = existing.WebhookRetirement,
            LastConcludedReplayJob = existing.LastConcludedReplayJob,
            AlertLifecycleId = existing.AlertLifecycleId,
            AlertRevision = existing.AlertRevision,
            AlertDisposition = existing.AlertDisposition,
            QuarantineEpisodeId = existing.QuarantineEpisodeId,
            QuarantineReason = existing.QuarantineReason,
            QuarantineReasonEpisodeId = existing.QuarantineReasonEpisodeId,
            NextEventSequenceNumber = existing.NextEventSequenceNumber,
            SubscribesToAllEvents = existing.SubscribesToAllEvents,
            LastHandledEventSequenceNumber = existing.LastHandledEventSequenceNumber,
            TailEventSequenceNumber = existing.TailEventSequenceNumber,
            RunningState = existing.RunningState,
            ReplayingPartitions = existing.ReplayingPartitions,
            CatchingUpPartitions = existing.CatchingUpPartitions,
            FailedPartitions = [],
            FailedPartitionCount = existing.FailedPartitionCount,
            IsReplaying = existing.IsReplaying,
            HandledEventCount = existing.HandledEventCount,
            HandledEventCountPerEventType = existing.HandledEventCountPerEventType
        };

        try
        {
            // A user-initiated transaction must run inside the execution strategy, since SQL Server and
            // PostgreSQL use retrying strategies that refuse transactions started outside them.
            await scope.DbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                scope.DbContext.ChangeTracker.Clear();
                await using var transaction = await scope.DbContext.Database.BeginTransactionAsync();
                await scope.DbContext.Observers.AddAsync(renamed);
                await scope.DbContext.SaveChangesAsync();
                await scope.DbContext.Observers.Where(observer => observer.Id == currentId).ExecuteDeleteAsync();
                await transaction.CommitAsync();
            });
        }
        catch (DbUpdateException)
        {
            // The transaction is rolled back on dispose (PostgreSQL aborts it on a unique violation).
            // Converge only when a peer completed this same rename: the source row is gone.
            await using var fresh = await database.Namespace(eventStore, @namespace);
            if (await fresh.DbContext.Observers.AnyAsync(observer => observer.Id == currentId))
            {
                throw;
            }
        }
    }

    static Observation.ObserverState[] MapAll(ObserverState[] rows) => rows.Select(row => row.ToKernel()).ToArray();

    static ObserverStateRevision RevisionOf(ObserverState? row) =>
        row is null ? ObserverStateRevision.Absent : ObserverStateRevision.FromStored(row.Revision);

    static ObserverStateSaveResult? Resolve(ObserverState? row, EventSequenceId owner, ObserverStateRevision expected, ObserverStateRevision proposed) =>
        ObserverStateSaveResolution.Resolve(row?.Owner is string storedOwner ? new(storedOwner) : null, RevisionOf(row), owner, expected, proposed);

    static void StageSnapshot(NamespaceDbContext context, ObserverState entity, ObserverState? existing)
    {
        if (existing is null)
        {
            context.Observers.Add(entity);
            return;
        }

        PreserveControl(entity, existing);
        entity.RunningStateChangedAt = existing.RunningStateChangedAt;
        entity.LastSeenAt = existing.LastSeenAt;

        // EF includes the original revision, owner and type-set control in the update predicate.
        context.Entry(existing).CurrentValues.SetValues(entity);
    }

    static Task<Exception?> SaveWithoutRetry(NamespaceDbContext context) =>
        context.Database.CreateExecutionStrategy().ExecuteAsync<Exception?>(async () =>
        {
            // Contain the error inside the strategy so it cannot replay a potentially committed write.
            try
            {
                await context.SaveChangesAsync();
                return null;
            }
            catch (Exception error)
            {
                return error;
            }
        });

    static void PreserveControl(ObserverState entity, ObserverState existing)
    {
        if (entity.TypeSetControl is null)
        {
            entity.TypeSetControl = existing.TypeSetControl;
        }
        else
        {
            var requested = ObserverTypeSetControlJson.Deserialize(entity.TypeSetControl);
            var stored = ObserverTypeSetControlJson.Deserialize(existing.TypeSetControl);
            if (stored is not null && requested?.Revision.Value < stored.Revision.Value)
            {
                entity.TypeSetControl = existing.TypeSetControl;
            }
        }

        entity.Initialization ??= existing.Initialization;
    }

    async Task<ObserverStateSaveResult> VerifySave(
        ObserverId id,
        EventSequenceId owner,
        (ObserverStateRevision Expected, ObserverStateRevision Proposed) revisions,
        Exception error)
    {
        ObserverState? row;
        try
        {
            row = await ReadRow(id);
        }
        catch (Exception readError) when (readError is not OperationCanceledException)
        {
            throw new ObserverStateSaveOutcomeUnknown(id, error);
        }

        if (error is DbUpdateConcurrencyException)
        {
            // With the same owner and revision, only an independent control write raced.
            return Resolve(row, owner, revisions.Expected, revisions.Proposed) ?? throw error;
        }

        var result = ObserverStateSaveResolution.ResolveByRevision(RevisionOf(row), revisions.Expected, revisions.Proposed);
        return result ?? throw new ObserverStateSaveOutcomeUnknown(id, error);
    }

    async Task<ObserverState?> ReadRow(ObserverId observerId)
    {
        // Key parsing can yield a null observer ID for an empty leading key segment.
        if (observerId is null || string.IsNullOrEmpty(observerId.Value)) return null;

        await using var scope = await database.Namespace(eventStore, @namespace);
        return await scope.DbContext.Observers.AsNoTracking().FirstOrDefaultAsync(row => row.Id == observerId.Value);
    }

    async Task<IEnumerable<ObserverState>> GetAllRows()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        return await scope.DbContext.Observers.ToListAsync();
    }
}
