// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Settles a partition that is held for a catch-up no job owns any more.
/// </content>
/// <remarks>
/// The shared cursor can be past the events the partition still waits for, so dropping the hold would skip them. A claim
/// does not say whether it was granted for a catch-up or filled in from the shared cursor, so its position is never used:
/// only the request of a stored job under the claim's epoch says where the partition has to continue (DR0018, #7054).
/// </remarks>
public partial class Observer
{
    /// <summary>
    /// The failure text of a lost catch-up. It is stored with the failure and is what identifies it, so it must never change:
    /// failures stored with another text would become retryable, and a retry clears them without handling the missing events.
    /// </summary>
    internal const string LostCatchUpReason = "The catch-up of this partition stopped and there is no reliable record of where it has to continue, so events may be missing. For a reactor, replay the partition. For a projection or a reducer, replay the whole observer, because replaying one partition does not rebuild its read model. Until then it can not be retried and its quarantine can not be cleared. If the observer can not be replayed, clearing all its failed partitions is the only way out, and the missing events are then never handled.";

    /// <summary>
    /// The failure text of a replay that stopped partway. It identifies the failure like <see cref="LostCatchUpReason"/> and must never change either.
    /// </summary>
    internal const string InterruptedReplayReason = "The replay of this partition stopped before it was done and no job continues it, so events may be missing. For a reactor, replay the partition. For a projection or a reducer, replay the whole observer, because replaying one partition does not rebuild its read model. Until then it can not be retried and its quarantine can not be cleared. If the observer can not be replayed, clearing all its failed partitions is the only way out, and the missing events are then never handled.";

    /// <summary>
    /// The partitions whose hold must outlive a concluding observer-wide catch-up, because it started past what they miss.
    /// </summary>
    readonly HashSet<Key> _ownerlessCatchUps = [];

    /// <summary>
    /// The partitions whose lost catch-up is recorded as a failure in memory only. Their hold stays until it is stored.
    /// </summary>
    readonly HashSet<Key> _lostCatchUpsNotStored = [];

    IGrainTimer? _ownerlessCatchUpTimer;

    /// <summary>
    /// Takes over the ownerless catch-up holds that can not be dropped without risking skipped events.
    /// </summary>
    /// <param name="state">The <see cref="ObserverState"/> routing works on.</param>
    /// <param name="ownerless">The partitions held for a catch-up that no outstanding job owns.</param>
    /// <returns>The partitions that keep their hold until the observer has settled them, outside the routing turn.</returns>
    internal Key[] TakeOverOwnerlessCatchUps(ObserverState state, Key[] ownerless)
    {
        // Recovery owns a failed partition and a replay reads the whole partition. A partition registered by the
        // observer-wide catch-up has no claim of its own; that catch-up starts again from the shared cursor, so events the
        // partition was missing before that cursor are not found here.
        var registeredByObserverCatchUp = state.ObserverWideClaim is { Holder: ClaimHolderKind.ObserverCatchUp };
        var taken = ownerless.Where(partition =>
            !HasStoredFailure(partition) &&
            !state.ReplayingPartitions.Contains(partition) &&
            (!registeredByObserverCatchUp || PartitionCatchUpClaim(state, partition) is not null)).ToArray();
        if (registeredByObserverCatchUp)
        {
            foreach (var partition in ownerless.Where(_ => !HasStoredFailure(_) && !state.ReplayingPartitions.Contains(_)).Except(taken))
            {
                logger.ReleasingHoldRegisteredByObserverCatchUp(_observerId, partition);
            }
        }

        // Routing sees every hold, so what it did not take over is owned, failed or released.
        _ownerlessCatchUps.Clear();
        if (taken.Length == 0) return taken;

        _ownerlessCatchUps.UnionWith(taken);
        _ownerlessCatchUpTimer?.Dispose();
        _ownerlessCatchUpTimer = this.RegisterGrainTimer(
            SettleOwnerlessCatchUps,
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan });
        return taken;
    }

    /// <summary>
    /// Remembers the catch-up holds routing could not find an owner for, because the jobs could not be looked up.
    /// </summary>
    /// <param name="state">The <see cref="ObserverState"/> routing works on.</param>
    /// <remarks>
    /// Until a routing can tell, a concluding observer-wide catch-up must not release them. A partition whose own job does
    /// run is released when that job reports.
    /// </remarks>
    internal void RememberUnresolvedCatchUps(ObserverState state)
    {
        _ownerlessCatchUps.Clear();
        _ownerlessCatchUps.UnionWith(state.CatchingUpPartitions.Where(partition =>
            !HasStoredFailure(partition) &&
            !state.ReplayingPartitions.Contains(partition) &&
            PartitionCatchUpClaim(state, partition) is not null));
    }

    /// <summary>
    /// Checks whether a failure stands for a lost catch-up or an interrupted replay, which only a replay recovers.
    /// </summary>
    /// <param name="failure">The failure to check.</param>
    /// <returns>True when any attempt recorded it.</returns>
    /// <remarks>
    /// A later attempt, such as one from a replay that failed, does not bring the missing events back. A replay start is only
    /// recorded on such a failure, so it identifies the failure also after the original attempt was trimmed.
    /// </remarks>
    static bool HasLostItsCatchUp(FailedPartition failure) =>
        RefusedRetryAttempt(failure) is not null ||
        failure.Attempts.Any(_ => _.Messages.SequenceEqual([LostCatchUpReason]) || _.Messages.SequenceEqual([InterruptedReplayReason]) || IsReplayStartMark(_));

    static FailedPartitionAttempt? RefusedRetryAttempt(FailedPartition failure) =>
        failure.Attempts.FirstOrDefault(_ => _.Messages.SequenceEqual([ObserverSubscriberResult.RefusedRetryReason]));

    static PartitionClaim? PartitionCatchUpClaim(ObserverState state, Key partition) =>
        state.PartitionClaims?.FirstOrDefault(_ => _.Partition == partition && _.Holder == ClaimHolderKind.PartitionCatchUp);

    bool HasStoredFailure(Key partition) => Failures.IsFailed(partition) && !_lostCatchUpsNotStored.Contains(partition);

    IEnumerable<Key> UnsettledCatchUps() => _ownerlessCatchUps.Where(State.CatchingUpPartitions.Contains);

    async Task SettleOwnerlessCatchUps(CancellationToken cancellationToken)
    {
        // Whatever can not be settled now keeps its hold, and the next routing hands it over again.
        var claims = _ownerlessCatchUps.ToDictionary(_ => _, _ => PartitionCatchUpClaim(State, _));
        try
        {
            var stored = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetJobs(new JobQuery { Take = 0 });
            if (!stored.TryGetResult(out var jobs))
            {
                logger.KeepingOwnerlessCatchUpHolds(claims.Count);
                return;
            }

            foreach (var (partition, claim) in claims)
            {
                await TrySettleOwnerlessCatchUp(partition, claim, jobs);
            }
        }
#pragma warning disable CA1031 // Whatever can not be read now leaves the partition held.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            logger.SettlingOwnerlessCatchUpsFailed(exception);
        }
    }

    async Task TrySettleOwnerlessCatchUp(Key partition, PartitionClaim? claim, IEnumerable<JobState> jobs)
    {
        try
        {
            await SettleOwnerlessCatchUp(partition, claim, jobs);
        }
#pragma warning disable CA1031 // One partition that can not be settled must not keep the others waiting.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            logger.SettlingOwnerlessCatchUpsFailed(exception);
        }
    }

    async Task SettleOwnerlessCatchUp(Key partition, PartitionClaim? claim, IEnumerable<JobState> jobs)
    {
        if (!CanSettleOwnerlessCatchUp(partition)) return;
        if (Failures.IsFailed(partition))
        {
            await StoreLostCatchUp(partition);
            await ReleaseOwnerlessCatchUpHold(partition);
            return;
        }

        // A claim that changed since the jobs were read belongs to a catch-up that is not among them. A claim that was
        // missing is filled in by any state write, so its appearance says nothing.
        if (claim is not null && PartitionCatchUpClaim(State, partition)?.Epoch != claim.Epoch) return;
        if (jobs.PartitionsHeldBy<CatchUpObserverPartitionRequest>(_observerKey, DateTimeOffset.UtcNow, State).Contains(partition)) return;

        var request = jobs.Select(_ => _.Request).OfType<CatchUpObserverPartitionRequest>().FirstOrDefault(_ =>
            claim is not null && _.ObserverKey == _observerKey && _.Key == partition && _.OwnershipEpoch == claim.Epoch.Value && _.FromSequenceNumber.IsActualValue);
        var from = request?.FromSequenceNumber ?? (HandedOverCatchUpOf(partition) is { } handedOver ? handedOver.ResumePosition : EventSequenceNumber.Unavailable);
        if (!from.IsActualValue)
        {
            // The failure is stored before the hold goes, so a crash in between can not let later events through.
            logger.OwnerlessCatchUpHasNoReliablePosition(partition, claim?.ResumePosition ?? EventSequenceNumber.Unavailable);
            _lostCatchUpsNotStored.Add(partition);
            await QuarantinePartitionWithoutPosition(partition, LostCatchUpReason);
            await ReleaseOwnerlessCatchUpHold(partition);
            return;
        }

        await RestartOwnerlessCatchUp(partition, from);
    }

    /// <summary>
    /// Gets the claim of a catch-up that took over from a replay and has no job yet.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <returns>The claim, or null when the partition has none.</returns>
    /// <remarks>
    /// The pending catch-up records the first undelivered event. A normal claim can name its catch-up job but its resume
    /// position alone does not establish which events that job owed.
    /// </remarks>
    PartitionClaim? HandedOverCatchUpOf(Key partition) =>
        State.CatchingUpPartitions.Contains(partition) &&
        _shadowClaims.ClaimFor(partition) is { Holder: ClaimHolderKind.PartitionCatchUp, Job: { } job } claim &&
        job != JobId.NotSet &&
        claim.PendingWork is [{ Holder: ClaimHolderKind.PartitionCatchUp } pending] &&
        pending.Partition == partition && pending.From == claim.ResumePosition
            ? claim
            : null;

    /// <summary>
    /// Lets a catch-up take over from a replay that ends, when the observer's cursor does not lead to the events after it.
    /// </summary>
    /// <param name="partition">The partition whose replay ends.</param>
    /// <param name="replayJob">The job that ran the replay.</param>
    /// <param name="from">The first event the replay did not read.</param>
    /// <returns>The epoch of the claim, or null when nothing was handed over.</returns>
    /// <remarks>
    /// The caller stores it in the write that removes the replay's hold, so that a restart before the catch-up starts finds
    /// the partition owned.
    /// </remarks>
    ClaimEpoch? HandOverReplayToCatchUp(Key partition, JobId? replayJob, EventSequenceNumber from)
    {
        if (replayJob is null || replayJob == JobId.NotSet || !from.IsActualValue ||
            !CanGrantClaims() || IsQuarantined || IsObserverReplaying() || HasStoredFailure(partition))
        {
            return null;
        }

        // A catch-up of the whole observer left the partition out while it was replayed, and moves the cursor when it ends.
        if (from >= State.NextEventSequenceNumber && _shadowClaims.ObserverWide?.Holder != ClaimHolderKind.ObserverCatchUp) return null;

        State.CatchingUpPartitions.Add(partition);
        _partitionHoldsVersion++;
        InvalidateLagGauge();
        GuardShadowClaims(() => ReportShadowDivergences(_shadowClaims.Grant(
            partition, ClaimHolderKind.PartitionCatchUp, replayJob, from, [new(partition, ClaimHolderKind.PartitionCatchUp, from, _clock.GetUtcNow())])));
        return HandedOverCatchUpOf(partition)?.Epoch;
    }

    async Task ReleaseHandedOverCatchUp(Key partition)
    {
        if (HandedOverCatchUpOf(partition) is null) return;
        ShadowHandOverPartition(partition, ClaimHolderKind.PartitionCatchUp);

        // The hold can also be a registration of the observer's own catch-up, which releases it when it ends.
        if (_shadowClaims.ObserverWide?.Holder == ClaimHolderKind.ObserverCatchUp)
        {
            await WriteStateAsync();
            return;
        }

        await ReleaseOwnerlessCatchUpHold(partition);
    }

    void DropHandedOverCatchUpHold(Key partition, ClaimEpoch? handedOver)
    {
        if (handedOver is not null && _shadowClaims.ObserverWide?.Holder != ClaimHolderKind.ObserverCatchUp) ReleaseCatchUpHold(partition);
    }

    async Task StoreLostCatchUp(Key partition)
    {
        if (!_lostCatchUpsNotStored.Contains(partition)) return;
        await _alertMutationLock.WaitAsync();
        try
        {
            await PersistLostCatchUpFailure(partition);
            await WriteStateAsync();
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    async Task PersistLostCatchUpFailure(Key partition)
    {
        await WriteFailedPartitions();
        _lostCatchUpsNotStored.Remove(partition);
    }

    async Task RestartOwnerlessCatchUp(Key partition, EventSequenceNumber fromSequenceNumber)
    {
        var needed = await NeedsCatchup(partition, fromSequenceNumber);
        if (!CanSettleOwnerlessCatchUp(partition)) return;
        if (needed.TryGetError(out var error) && error != GetSequenceNumberError.NotFound)
        {
            logger.KeepingOwnerlessCatchUpHolds(1);
            return;
        }

        if (needed.TryGetResult(out var hasEvents) && hasEvents)
        {
            var before = PartitionCatchUpClaim(State, partition)?.Epoch;
            await StartCatchupJob(partition, fromSequenceNumber);

            // Without a client nothing starts, and the partition stays unsettled until the observer routes again.
            if (PartitionCatchUpClaim(State, partition)?.Epoch != before) _ownerlessCatchUps.Remove(partition);
            return;
        }

        await ReleaseOwnerlessCatchUpHold(partition);
    }

    /// <summary>
    /// Checks whether the hold of a partition may be settled now.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <returns>True when the observer may settle it.</returns>
    /// <remarks>
    /// Without a subscription there are no event types to look for, which would read as nothing left to catch up.
    /// </remarks>
    bool CanSettleOwnerlessCatchUp(Key partition) =>
        !IsRetired && !_removed && KeyOwnsDefinition && !IsQuarantined && !IsObserverReplaying() &&
        _subscription.IsSubscribed && State.CatchingUpPartitions.Contains(partition);

    async Task ReleaseOwnerlessCatchUpHold(Key partition)
    {
        _ownerlessCatchUps.Remove(partition);
        if (!State.CatchingUpPartitions.Remove(partition)) return;
        _partitionHoldsVersion++;
        QueueRecoveriesReleasedByCatchUp();
        InvalidateLagGauge();
        await WriteStateAsync();

        // A replay asked for while the partition was held is waiting for this release.
        var heldBackFrom = _heldBackDeliveries.TryGetValue(partition, out var heldBack) ? heldBack.First : State.NextEventSequenceNumber;
        await DrainCatchUpPartitionReplay(partition, heldBackFrom);
    }

    /// <summary>
    /// Checks whether a completed partition replay handled every event a failure without a position can stand for.
    /// </summary>
    /// <param name="partition">The partition that was replayed.</param>
    /// <param name="jobId">The job that ran the replay, when it is known.</param>
    /// <param name="failedAt">When the failure's last attempt was recorded, before reading the job.</param>
    /// <param name="mustReplaceReadModel">Whether the replay must also have replaced the stored read model with a rebuilt one.</param>
    /// <returns>True when the replay proved it covered the whole partition and the failure is older than the replay.</returns>
    async Task<bool> ReplayedEverythingSinceFailureWithoutPosition(Key partition, JobId? jobId, DateTimeOffset failedAt, bool mustReplaceReadModel = false)
    {
        if (jobId is null || jobId == JobId.NotSet) return false;
        try
        {
            var jobs = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;
            var result = await jobs.Read<JobStateWithLastHandledEvent>(jobId);
            if (!result.TryGetResult(out var job) ||
                job is not { AllReadEventsAcknowledged: true, EventTypesRead: not null, Status: JobStatus.Running or JobStatus.CompletedSuccessfully } ||
                job.Progress is not { TotalSteps: > 0, HasFailures: false, StoppedSteps: 0, IsCompleted: true } ||
                job.Request is not ReplayObserverPartitionRequest { ReplaysAllEventTypes: true } request ||
                request.ObserverKey != _observerKey || request.Key != partition ||
                request.FromSequenceNumber != EventSequenceNumber.First || request.ToSequenceNumber != EventSequenceNumber.Max ||
                failedAt > job.Created ||
                (mustReplaceReadModel && !job.ReadModelReplaced))
            {
                return false;
            }

            var currentEventTypes = await GetEventTypes();
            return CoversCurrentSubscription(job, request, currentEventTypes);
        }
#pragma warning disable CA1031 // Without the job there is no proof, and the failure stays for the operator.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            logger.FailedReadingReplayJobForFailureWithoutPosition(exception, partition, jobId);
            return false;
        }
    }

    /// <summary>
    /// Resolves a failure that only a replay can recover, when a completed replay of the whole observer covered its partition.
    /// </summary>
    /// <param name="failure">The failure to resolve.</param>
    /// <param name="replayedPartitions">The partitions the replay handled successfully, and how far.</param>
    /// <param name="coversEveryEventType">Whether the replay read every event type the observer observes now.</param>
    /// <param name="replayStartedAt">When the replay started.</param>
    /// <param name="confirmsCoverage">Any additional evidence required to clear this failure.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The replay read the partition from its first event, so the failure needs no position. Events after what it handled
    /// are caught up from the observer's own cursor, as for every other partition.
    /// </remarks>
    async Task ResolveFailureCoveredByFullReplay(FailedPartition failure, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, bool coversEveryEventType, DateTimeOffset replayStartedAt, Func<EventSequenceNumber, Task<bool>>? confirmsCoverage = null)
    {
        var lastAttempt = failure.LastAttempt;
        if (!coversEveryEventType ||
            !replayedPartitions.TryGetValue(failure.Partition, out var handledTo) || !handledTo.IsActualValue ||
            (lastAttempt.SequenceNumber.IsActualValue && lastAttempt.SequenceNumber > handledTo) ||
            lastAttempt.Occurred > replayStartedAt ||
            (confirmsCoverage is not null && !await confirmsCoverage(handledTo)) ||
            !await ResolveFailedPartition(failure.Partition, replayedFailure: (failure, lastAttempt)))
        {
            logger.PartitionNeedsAnotherFullReplay(failure.Partition);
        }
    }

    /// <summary>
    /// Checks whether a full partition replay read and delivered everything the observer subscribes to now. The observer
    /// can have been redefined since the replay started.
    /// </summary>
    /// <param name="job">The job that ran the replay.</param>
    /// <param name="request">The request the job ran.</param>
    /// <param name="currentEventTypes">The event types the observer observes now.</param>
    /// <returns>True when the replay covered the current subscription.</returns>
    bool CoversCurrentSubscription(JobStateWithLastHandledEvent job, ReplayObserverPartitionRequest request, EventTypeSet currentEventTypes)
    {
        var readEveryType = !request.EventTypes.Any() && ObserverReaderScope.ForRequest(request.ReaderScope, request.EventTypes).IsWildcard;
        if (ReaderScope.IsWildcard && !readEveryType) return false;

        var readTypeIds = job.EventTypesRead.Select(_ => _.Id).ToHashSet();
        if (!currentEventTypes.All(_ => readTypeIds.Contains(_.Id))) return false;

        // Without a record of the filters, the replay may have left events out.
        if (job.FiltersApplied is not { } applied) return false;

        // Filters only leave events out, so a replay without any covers whatever filters the observer has now.
        if (applied is { Tags.Count: 0, EventSourceType: "", EventStreamType: "" }) return true;
        return _subscription.IsSubscribed &&
            FiltersAreEqual(applied.ToObserverFilters(), ObserverDurableSubscriptionFilters.From(_subscription.Filters)?.ToObserverFilters());
    }
}
