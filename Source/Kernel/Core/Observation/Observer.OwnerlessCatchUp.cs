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
/// The claim of an observer-wide catch-up records where its job started, so the partitions it registered can continue
/// from there once that catch-up is lost (#7081).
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
    /// The most holds settled in one go. Settling holds back live delivery, so the rest wait for the next pass.
    /// </summary>
    const int MaxHoldsSettledPerPass = 50;

    /// <summary>
    /// How many times the catch-up of a partition may be started without completing, before the partition is recorded as failed.
    /// </summary>
    const int MaxStartsWithoutJob = 5;

    /// <summary>
    /// How long settling waits before it looks again, when the owner of the observer-wide catch-up is changing.
    /// </summary>
    static readonly TimeSpan _settlingRetryDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The partitions whose hold must outlive a concluding observer-wide catch-up, because it started past what they miss.
    /// </summary>
    readonly HashSet<Key> _ownerlessCatchUps = [];

    /// <summary>
    /// The partitions whose lost catch-up is recorded as a failure in memory only. Their hold stays until it is stored.
    /// </summary>
    readonly HashSet<Key> _lostCatchUpsNotStored = [];

    /// <summary>
    /// Where held partitions have to continue, with the claim of each of them: those of a lost observer-wide catch-up, and those
    /// whose own catch-up has reported that it is done while an observer-wide one could still be running.
    /// A position counts only while the partition still has that claim. It is lost with the activation; the claim is stored,
    /// so the partition is then recorded as failed instead of being released.
    /// </summary>
    readonly Dictionary<Key, (ClaimEpoch Epoch, EventSequenceNumber Position, bool Reported)> _lostObserverCatchUps = [];

    /// <summary>
    /// How many times the catch-up of a partition has been started since the observer took over its hold without it completing.
    /// </summary>
    readonly Dictionary<Key, int> _startsWithoutJob = [];

    readonly Queue<Key> _holdsToSettle = [];

    IGrainTimer? _ownerlessCatchUpTimer;

    /// <summary>
    /// Takes over the ownerless catch-up holds that can not be dropped without risking skipped events.
    /// </summary>
    /// <param name="state">The <see cref="ObserverState"/> routing works on.</param>
    /// <param name="ownerless">The partitions held for a catch-up that no outstanding job owns.</param>
    /// <returns>The partitions that keep their hold until the observer has settled them, outside the routing turn.</returns>
    internal Key[] TakeOverOwnerlessCatchUps(ObserverState state, Key[] ownerless)
    {
        // Recovery owns a failed partition and a replay reads the whole partition.
        var unsettled = ownerless.Where(_ => !HasStoredFailure(_) && !state.ReplayingPartitions.Contains(_)).ToArray();
        var taken = state.ObserverWideClaim is { Holder: ClaimHolderKind.ObserverCatchUp } lost
            ? TakeOverFromLostObserverCatchUp(state, lost, unsettled)
            : unsettled;

        // It holds the only record of where a partition has to continue until that partition has a claim of its own.
        GuardShadowClaims(() =>
        {
            if (taken.All(_ => _shadowClaims.ClaimFor(_) is not null)) DropCatchUpClaimWithoutJob();
        });

        // Routing sees every hold, so what it did not take over is owned, failed or released.
        // The exception is a partition whose own catch-up is done: its job can still be listed as running.
        var toSettle = taken.Union(KeptCatchUps(state)).ToArray();
        _ownerlessCatchUps.Clear();
        _ownerlessCatchUps.UnionWith(toSettle);
        foreach (var partition in _lostObserverCatchUps.Keys.Where(_ => !_ownerlessCatchUps.Contains(_)).ToArray())
        {
            _lostObserverCatchUps.Remove(partition);
        }

        foreach (var partition in _startsWithoutJob.Keys.Where(_ => !_ownerlessCatchUps.Contains(_)).ToArray()) _startsWithoutJob.Remove(partition);
        ForgetReplaysOfReleasedCatchUps(state);

        _holdsToSettle.Clear();
        if (toSettle.Length == 0) return taken;

        foreach (var partition in toSettle) _holdsToSettle.Enqueue(partition);
        ScheduleSettlingOfOwnerlessCatchUps();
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
    /// A later attempt, such as one from a replay that failed, does not bring the missing events back.
    /// </remarks>
    static bool HasLostItsCatchUp(FailedPartition failure) =>
        failure.Attempts.Any(_ => _.Messages.SequenceEqual([LostCatchUpReason]) || _.Messages.SequenceEqual([InterruptedReplayReason]));

    static PartitionClaim? PartitionCatchUpClaim(ObserverState state, Key partition) =>
        state.PartitionClaims?.FirstOrDefault(_ => _.Partition == partition && _.Holder == ClaimHolderKind.PartitionCatchUp);

    /// <summary>
    /// Takes over the holds an observer-wide catch-up without an outstanding job has left behind.
    /// </summary>
    /// <param name="state">The <see cref="ObserverState"/> routing works on.</param>
    /// <param name="lost">The claim of the lost catch-up.</param>
    /// <param name="unsettled">The partitions to consider.</param>
    /// <returns>The partitions to settle. The others are safe to release.</returns>
    /// <remarks>
    /// A partition the catch-up registered has no claim of its own. While the shared cursor is not past where the catch-up
    /// started, the next one covers it. Otherwise it needs a catch-up of its own, and gets a claim in the same write as the
    /// routing, before another observer-wide catch-up can replace the only record of the position.
    /// </remarks>
    Key[] TakeOverFromLostObserverCatchUp(ObserverState state, ObserverWideClaim lost, Key[] unsettled)
    {
        var registered = unsettled.Where(_ => PartitionCatchUpClaim(state, _) is null).ToArray();
        if (registered.Length == 0) return unsettled;

        var cursor = state.NextEventSequenceNumber;
        if (!cursor.IsActualValue || (lost.ResumePosition.IsActualValue && cursor <= lost.ResumePosition))
        {
            foreach (var partition in registered) logger.ReleasingHoldRegisteredByObserverCatchUp(_observerId, partition);
            return [.. unsettled.Except(registered)];
        }

        logger.CatchingUpPartitionsOfLostObserverCatchUp(_observerId, registered.Length, lost.ResumePosition, cursor);
        foreach (var partition in registered) ClaimPartitionOfLostObserverCatchUp(partition, lost.ResumePosition);
        return unsettled;
    }

    void ClaimPartitionOfLostObserverCatchUp(Key partition, EventSequenceNumber position) =>
        GuardShadowClaims(() =>
        {
            // The lost catch-up still has the observer-wide claim, so the grant always reports an exclusion that says nothing.
            _shadowClaims.Grant(partition, ClaimHolderKind.PartitionCatchUp, null, position);
            if (position.IsActualValue && _shadowClaims.ClaimFor(partition) is { } claim)
            {
                _lostObserverCatchUps[partition] = (claim.Epoch, position, Reported: false);
            }
        });

    /// <summary>
    /// Keeps where the partitions registered by an earlier observer-wide catch-up have to continue, before a new one that
    /// starts later takes its claim.
    /// </summary>
    /// <param name="from">Where the new catch-up starts.</param>
    /// <remarks>
    /// Routing normally takes these partitions over first. It can not when the jobs could not be looked up, and the earlier
    /// job can also disappear after that lookup. The new catch-up leaves the partitions out, because it would deliver later
    /// events to them before the ones they wait for.
    /// </remarks>
    void ClaimPartitionsBeforeAnotherObserverCatchUp(EventSequenceNumber from)
    {
        if (!from.IsActualValue ||
            _shadowClaims.ObserverWide is not { Holder: ClaimHolderKind.ObserverCatchUp } earlier ||
            (earlier.ResumePosition.IsActualValue && from <= earlier.ResumePosition))
        {
            return;
        }

        _ownerlessCatchUps.UnionWith(ClaimPartitionsRegisteredBy(earlier));
    }

    /// <summary>
    /// Keeps where the partitions registered by the observer-wide catch-up have to continue, before a replay of the observer
    /// takes its claim. The replay covers them when it completes, but not when it is refused or cancelled.
    /// </summary>
    void ClaimPartitionsBeforeObserverReplay()
    {
        if (_shadowClaims.ObserverWide is { Holder: ClaimHolderKind.ObserverCatchUp } claim) ClaimPartitionsRegisteredBy(claim);
    }

    Key[] ClaimPartitionsRegisteredBy(ObserverWideClaim catchUp)
    {
        var registered = ShadowCatchingUpPartitions().Where(_ => _shadowClaims.ClaimFor(_) is null).ToArray();
        foreach (var partition in registered) ClaimPartitionOfLostObserverCatchUp(partition, catchUp.ResumePosition);
        return registered;
    }

    /// <summary>
    /// Checks whether a partition can wait for events before the shared cursor, so its hold must outlive a replay that
    /// ended without covering it.
    /// </summary>
    /// <param name="partition">The partition to check.</param>
    /// <returns>True when catching up from the shared cursor could skip events of the partition.</returns>
    /// <remarks>
    /// A claim that starts before the cursor says that events can be missing, not from where. One without a position was
    /// granted by a catch-up whose start is unknown, so events can be missing there as well.
    /// </remarks>
    bool CanWaitBehindTheCursor(Key partition)
    {
        var cursor = State.NextEventSequenceNumber;
        if (!cursor.IsActualValue || _shadowClaims.ClaimFor(partition) is not { Holder: ClaimHolderKind.PartitionCatchUp } claim) return false;
        if (_lostObserverCatchUps.TryGetValue(partition, out var lost) && lost.Epoch == claim.Epoch) return cursor > lost.Position;
        return !claim.ResumePosition.IsActualValue || claim.ResumePosition < cursor;
    }

    void ScheduleSettlingOfOwnerlessCatchUps(TimeSpan delay = default)
    {
        _ownerlessCatchUpTimer?.Dispose();
        _ownerlessCatchUpTimer = this.RegisterGrainTimer(
            SettleOwnerlessCatchUps,
            new GrainTimerCreationOptions { DueTime = delay, Period = Timeout.InfiniteTimeSpan });
    }

    bool HasStoredFailure(Key partition) => Failures.IsFailed(partition) && !_lostCatchUpsNotStored.Contains(partition);

    IEnumerable<Key> UnsettledCatchUps() => _ownerlessCatchUps.Where(State.CatchingUpPartitions.Contains);

    async Task SettleOwnerlessCatchUps(CancellationToken cancellationToken)
    {
        if (HasCatchupOwnershipInFlight())
        {
            ScheduleSettlingOfOwnerlessCatchUps(_settlingRetryDelay);
            return;
        }

        await SettleNextHolds();
    }

    async Task SettleNextHolds()
    {
        // Whatever can not be settled now keeps its hold, and the next routing hands it over again.
        var ownership = CurrentCatchUpOwnership();
        var claims = NextHoldsToSettle().ToDictionary(_ => _, _ => PartitionCatchUpClaim(State, _));
        try
        {
            var stored = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetJobs(new JobQuery { Take = 0 });
            if (!stored.TryGetResult(out var jobs))
            {
                logger.KeepingOwnerlessCatchUpHolds(claims.Count);
                return;
            }

            var delivered = await PartitionsLiveObserverCatchUpsDeliverTo(claims.Keys, jobs);
            if (delivered.Count > 0) logger.WaitingForCatchUpThatDeliversToOwnerlessHolds(delivered.Count);
            var pass = new SettlingPass();
            foreach (var (partition, claim) in claims.Where(_ => !delivered.Contains(_.Key)))
            {
                await TrySettleOwnerlessCatchUp(partition, claim, jobs, ownership, pass);
            }

            if (_holdsToSettle.Count > 0) ScheduleSettlingOfOwnerlessCatchUps(IsCatchUpOwnershipUnchanged(ownership) && !pass.LooksAgainLater ? TimeSpan.Zero : _settlingRetryDelay);
        }
#pragma warning disable CA1031 // Whatever can not be read now leaves the partition held.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            logger.SettlingOwnerlessCatchUpsFailed(exception);
        }
    }

    /// <summary>
    /// Finds the partitions an observer-wide catch-up that is still live can deliver to, also when it has lost its claim.
    /// </summary>
    /// <param name="partitions">The held partitions to consider.</param>
    /// <param name="jobs">The stored jobs.</param>
    /// <returns>The partitions that must keep their hold for now.</returns>
    /// <remarks>
    /// A catch-up of its own next to that job would deliver the events of the partition twice and out of order. The hold is
    /// settled by the routing that follows when the job is gone: the watchdog routes an observer with a hold nobody owns.
    /// A stopped job is not waited for, as it delivers nothing. An observer-wide catch-up that resumes it while the holds are
    /// being settled changes who owns catch-up, and the holds are then looked at again.
    /// </remarks>
    async Task<HashSet<Key>> PartitionsLiveObserverCatchUpsDeliverTo(IReadOnlyCollection<Key> partitions, IEnumerable<JobState> jobs)
    {
        var delivered = new HashSet<Key>();
        var now = DateTimeOffset.UtcNow;
        var jobSteps = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).JobSteps;
        foreach (var job in jobs.Where(_ =>
            _.Request is CatchUpObserverRequest request && request.ObserverKey == _observerKey &&
            _.IsLive(now) && !_concludedCatchUpJobs.Contains(_.Id)))
        {
            // Until its steps are started, their list is not complete.
            if (job.Status is not (JobStatus.StartingSteps or JobStatus.Running or JobStatus.Removing)) return [.. partitions];

            var scope = await CatchUpDeliveryScope.ReadFromList(jobSteps, job.Id);
            if (scope.WalkingEveryPartition) return [.. partitions];
            delivered.UnionWith(scope.Partitions);
        }

        delivered.IntersectWith(partitions);
        return delivered;
    }

    (int Epoch, int Registration, int Handovers) CurrentCatchUpOwnership() => (_catchUpOwnershipEpoch, _catchUpRegistrationVersion, _catchUpHandoversInFlight);

    /// <summary>
    /// Checks whether the observer-wide catch-up still has the owner it had when the jobs were read.
    /// </summary>
    /// <param name="ownership">The ownership before the jobs were read.</param>
    /// <returns>False when a catch-up concluded, started or registered since, so the jobs that were read say nothing about it.</returns>
    bool IsCatchUpOwnershipUnchanged((int Epoch, int Registration, int Handovers) ownership) => _pendingCatchUpAcquisition is null && ownership == CurrentCatchUpOwnership();

    List<Key> NextHoldsToSettle()
    {
        var next = new List<Key>();
        while (next.Count < MaxHoldsSettledPerPass && _holdsToSettle.TryDequeue(out var partition))
        {
            if (_ownerlessCatchUps.Contains(partition) && !next.Contains(partition)) next.Add(partition);
        }

        return next;
    }

    async Task TrySettleOwnerlessCatchUp(Key partition, PartitionClaim? claim, IEnumerable<JobState> jobs, (int Epoch, int Registration, int Handovers) ownership, SettlingPass pass)
    {
        try
        {
            await SettleOwnerlessCatchUp(partition, claim, jobs, ownership, pass);
        }
#pragma warning disable CA1031 // One partition that can not be settled must not keep the others waiting.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            logger.SettlingOwnerlessCatchUpsFailed(exception);
        }
    }

    async Task SettleOwnerlessCatchUp(Key partition, PartitionClaim? claim, IEnumerable<JobState> jobs, (int Epoch, int Registration, int Handovers) ownership, SettlingPass pass)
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

        // A job that has reported that it is done can still be listed as running, but it delivers nothing more.
        if (!HasReportedItsCatchUp(partition) && jobs.PartitionsHeldBy<CatchUpObserverPartitionRequest>(_observerKey, DateTimeOffset.UtcNow, State).Contains(partition)) return;

        if (_lostObserverCatchUps.TryGetValue(partition, out var lost) && _shadowClaims.ClaimFor(partition)?.Epoch == lost.Epoch)
        {
            await RestartOwnerlessCatchUp(partition, lost.Position, ownership, pass);
            return;
        }

        var request = jobs.Select(_ => _.Request).OfType<CatchUpObserverPartitionRequest>().FirstOrDefault(_ =>
            claim is not null && _.ObserverKey == _observerKey && _.Key == partition && _.OwnershipEpoch == claim.Epoch.Value && _.FromSequenceNumber.IsActualValue);
        if (request is null)
        {
            // The failure is stored before the hold goes, so a crash in between can not let later events through.
            logger.OwnerlessCatchUpHasNoReliablePosition(partition, claim?.ResumePosition ?? EventSequenceNumber.Unavailable);
            _lostCatchUpsNotStored.Add(partition);
            await QuarantinePartitionWithoutPosition(partition, LostCatchUpReason);
            await ReleaseOwnerlessCatchUpHold(partition);
            return;
        }

        await RestartOwnerlessCatchUp(partition, request.FromSequenceNumber, ownership, pass);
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

    async Task RestartOwnerlessCatchUp(Key partition, EventSequenceNumber fromSequenceNumber, (int Epoch, int Registration, int Handovers) ownership, SettlingPass pass)
    {
        Skips.ProbedFrom(partition, fromSequenceNumber);
        var heldBack = HeldBackRangeFrom(partition, fromSequenceNumber);
        var needed = await NeedsCatchup(partition, fromSequenceNumber);
        if (!CanSettleOwnerlessCatchUp(partition)) return;
        if (!IsCatchUpOwnershipUnchanged(ownership))
        {
            // Another observer-wide catch-up can deliver to the partition now, and the jobs that were read do not show it.
            _holdsToSettle.Enqueue(partition);
            return;
        }

        if (needed.TryGetError(out var error) && error != GetSequenceNumberError.NotFound)
        {
            logger.KeepingOwnerlessCatchUpHolds(1);
            return;
        }

        if (needed.TryGetResult(out var hasEvents) && hasEvents)
        {
            if (_startsWithoutJob.GetValueOrDefault(partition) >= MaxStartsWithoutJob)
            {
                await FailCatchUpThatCanNotStart(partition, fromSequenceNumber);
                return;
            }

            if (await ReplayedInsteadOfCaughtUp(partition, fromSequenceNumber, ownership, pass)) return;

            var before = PartitionCatchUpClaim(State, partition)?.Epoch;
            try
            {
                await StartCatchupJob(partition, fromSequenceNumber);
            }
            finally
            {
                // The start grants a new claim. If no job came of it, the next routing settles the partition from here again.
                if (_shadowClaims.ClaimFor(partition) is { } granted && granted.Epoch != before)
                {
                    _lostObserverCatchUps[partition] = (granted.Epoch, fromSequenceNumber, Reported: false);
                    _startsWithoutJob[partition] = _startsWithoutJob.GetValueOrDefault(partition) + 1;
                }
                else if (_lostObserverCatchUps.TryGetValue(partition, out var known))
                {
                    // No claim could be granted, but a job can be running now, and it has not reported.
                    _lostObserverCatchUps[partition] = known with { Reported = false };
                }
            }

            // Without a client nothing starts, and the partition stays unsettled until the observer routes again.
            if (PartitionCatchUpClaim(State, partition)?.Epoch != before) _ownerlessCatchUps.Remove(partition);
            return;
        }

        await ForgetUndeliverableHeldBackRange(partition, fromSequenceNumber, heldBack);
        if (!CanSettleOwnerlessCatchUp(partition)) return;
        if (HeldBackRangeFrom(partition, fromSequenceNumber) is not null || !IsCatchUpOwnershipUnchanged(ownership))
        {
            // An event was held back after storage was asked, or a catch-up that left the partition out has started meanwhile.
            _holdsToSettle.Enqueue(partition);
            return;
        }

        Skips.Release(partition, Skips.OwnershipTicket(partition));
        await ReleaseOwnerlessCatchUpHold(partition);
    }

    /// <summary>
    /// Records a partition as failed where its catch-up has to start, so the recovery of failed partitions takes it from there.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="fromSequenceNumber">Where the partition has to continue.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The hold is only released when the failure is stored, so later events can not get in front of the ones that wait.
    /// </remarks>
    async Task FailCatchUpThatCanNotStart(Key partition, EventSequenceNumber fromSequenceNumber)
    {
        logger.OwnerlessCatchUpCanNotStart(partition, MaxStartsWithoutJob, fromSequenceNumber);
        _lostCatchUpsNotStored.Add(partition);
        await PartitionFailed(partition, fromSequenceNumber, [$"The catch-up of this partition was started {MaxStartsWithoutJob} times without completing."], string.Empty);
        if (!Failures.IsFailed(partition)) return;
        _lostCatchUpsNotStored.Remove(partition);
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
        _startsWithoutJob.Remove(partition);
        _replaysOfLostCatchUps.Remove(partition);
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
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The replay read the partition from its first event, so the failure needs no position. Events after what it handled
    /// are caught up from the observer's own cursor, as for every other partition.
    /// </remarks>
    async Task ResolveFailureCoveredByFullReplay(FailedPartition failure, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, bool coversEveryEventType, DateTimeOffset replayStartedAt)
    {
        var lastAttempt = failure.LastAttempt;
        var covered = coversEveryEventType &&
            replayedPartitions.TryGetValue(failure.Partition, out var handledTo) && handledTo.IsActualValue &&
            (!lastAttempt.SequenceNumber.IsActualValue || lastAttempt.SequenceNumber <= handledTo) &&
            lastAttempt.Occurred <= replayStartedAt;
        if (!covered || !await ResolveFailedPartition(failure.Partition, replayedFailure: (failure, lastAttempt)))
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
