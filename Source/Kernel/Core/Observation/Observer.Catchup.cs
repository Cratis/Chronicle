// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    const int MinimumZeroWorkLapsBeforeBackingOff = 2;
    static readonly TimeSpan _catchUpBackoffBase = TimeSpan.FromSeconds(5);
    static readonly TimeSpan _catchUpBackoffCap = TimeSpan.FromMinutes(5);
    static readonly TimeSpan[] _shortCatchUpRetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5)];

    /// <summary>
    /// The jobs refused their scope since the latest acquisition began.
    /// </summary>
    readonly HashSet<JobId> _refusedCatchUpJobs = [];

    int _partitionHoldsVersion;
    int _catchUpConclusionsInFlight;

    /// <summary>
    /// Completes when every concluded catch-up job reporting back has had its position applied; null while none is being applied.
    /// </summary>
    TaskCompletionSource? _catchUpConclusionsApplied;

    /// <summary>
    /// Where the observer-wide catch-up being prepared reads from; null until the request is stamped.
    /// </summary>
    EventSequenceNumber? _preparingCatchUpFrom;

    /// <summary>
    /// The partitions the latest observer-wide catch-up leaves out: those that had failed when it was stamped, and those its reader was told to skip.
    /// </summary>
    HashSet<Key> _leftOutOfCatchUp = [];

    /// <summary>
    /// The last event of the sequence when the observer-wide catch-up being prepared was stamped; null until then.
    /// </summary>
    EventSequenceNumber? _preparingCatchUpTail;
    bool _preparingCatchUpHandedOver;
    JobId _registeredCatchUpJob = JobId.NotSet;
    int _catchUpRegistrationVersion;
    bool _catchUpWalkConcluded;

    JobId _acquiredCatchUpJob = JobId.NotSet;
    JobId _registeredBeforeAcquisition = JobId.NotSet;

    /// <summary>
    /// The claim epoch the latest acquisition stamped its job with; null until it has.
    /// </summary>
    ulong? _acquiredCatchUpEpoch;
    int _catchUpsInFlight;

    /// <summary>
    /// Counts the preparations begun, so that a check spanning an await can tell whether it still looks at the same one.
    /// </summary>
    int _catchUpPreparations;
    bool _restartingIncompleteCatchUp;

    /// <summary>
    /// Gets whether the restart of an incomplete catch-up is waiting for its backoff to elapse.
    /// </summary>
    internal bool IsBackingOffIncompleteCatchUp => _restartingIncompleteCatchUp && IsBackingOffCatchUp;

    bool IsBackingOffCatchUp => _catchUpBackoffUntil != default && DateTimeOffset.UtcNow < _catchUpBackoffUntil;

    /// <inheritdoc/>
    public async Task CatchUp()
    {
        if (!IsBackingOffIncompleteCatchUp && !await RecoverTerminalCatchUp()) return;
        if (IsBackingOffIncompleteCatchUp) return;
        _restartingIncompleteCatchUp = false;
        _catchUpsInFlight++;
        try
        {
            await AcquireOrAdoptCatchUp();
        }
        finally
        {
            _catchUpsInFlight--;
        }

        await RecoverRefusedCatchUp();
    }

    /// <inheritdoc/>
    public Task RegisterCatchingUpPartitions(IEnumerable<Key> partitions) =>
        RegisterCatchingUpPartitions(JobId.NotSet, null, partitions, _subscription.CatchesUpInOneSweep, preparingSteps: true);

    /// <inheritdoc/>
    public async Task<bool> RegisterCatchingUpPartitions(JobId jobId, ulong? ownershipEpoch, IEnumerable<Key> partitions, bool walkingEveryPartition = false, bool preparingSteps = false)
    {
        if (!CanRegisterCatchUp(jobId, ownershipEpoch))
        {
            await RefuseCatchUpRegistration(jobId, ownershipEpoch);
            return false;
        }

        using var scope = logger.BeginObserverScope(State.Identifier, _observerKey);
        logger.RegisteringCatchingUpPartitions();
        var added = partitions.Where(partition => !State.CatchingUpPartitions.Contains(partition)).ToArray();
        State.CatchingUpPartitions.UnionWith(added);
        var registrationVersion = ++_catchUpRegistrationVersion;
        _partitionHoldsVersion++;
        _walkingEveryPartition = walkingEveryPartition;
        _catchUpWalkConcluded = false;
        _registeredCatchUpJob = jobId;
        if (ownershipEpoch is ulong epoch)
        {
            AttachObserverWideJob(epoch, jobId);
        }
        else if (jobId != JobId.NotSet)
        {
            // Without a claim for the job, the write below would give each of its registrations a partition claim.
            ClaimCatchUpJob(jobId, null);
        }

        InvalidateLagGauge();
        await WriteStateAsync();
        if (!CanRegisterCatchUp(jobId, ownershipEpoch))
        {
            await UndoRefusedCatchUpRegistration(registrationVersion, added);
            await RefuseCatchUpRegistration(jobId, ownershipEpoch);
            return false;
        }

        _refusedCatchUpJobs.Clear();
        _isPreparingCatchup = false;
        if (preparingSteps && (walkingEveryPartition || State.CatchingUpPartitions.Count > 0))
        {
            _catchupRecoveryAttempts = 0;
        }

        return true;
    }

    /// <inheritdoc/>
    public Task CaughtUp(JobId jobId, EventSequenceNumber lastHandledEventSequenceNumber) =>
        CaughtUp(jobId, lastHandledEventSequenceNumber, EventSequenceNumber.Unavailable);

    /// <inheritdoc/>
    public Task CaughtUp(EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber) =>
        CaughtUp(JobId.NotSet, lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);

    /// <inheritdoc/>
    /// <remarks>
    /// Catch-up is over however it got here, so the preparing flag comes down with it. Lowering it only in
    /// <see cref="RegisterCatchingUpPartitions(IEnumerable{Key})"/> covers just the path where a brand-new job prepared steps.
    /// A job that was already running, one that was resumed, and one found with every step already completed
    /// and finalized rather than resumed all reach completion without preparing steps a second time, and each
    /// of them left the flag raised for the lifetime of the activation - which makes <c language="csharp">Handle</c> drop every
    /// live event and makes <see cref="States.Observing"/> skip its missed-events check, so the observer never
    /// observes anything again. The watchdog then clears the flag, routes, and catch-up concludes the same way
    /// on the next tick, five times over, until the observer is quarantined for a strand that was never its
    /// own fault.
    /// <para>
    /// Events the observer's filters exclude are read but never handled, so the last handled event cannot say how
    /// far catch-up got. The next event sequence number moves past the last event read as well; otherwise the
    /// excluded events after the last handled one look unhandled to routing, which would start another catch-up
    /// that reads them again and concludes the same way, without end.
    /// </para>
    /// </remarks>
    public async Task CaughtUp(JobId jobId, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber)
    {
        if (jobId != JobId.NotSet && _terminalCatchUpInFlight != jobId &&
            _terminalCatchUpFence?.Job == jobId && _terminalCatchUpCheck is { } checking)
        {
            // The routing read will either apply a terminal result or leave a running job to this callback.
            // It does not await a callback, so waiting here cannot hold its conclusion open.
            await checking.Task;
        }
        if (IsRetired || _removed || (jobId != JobId.NotSet &&
            (jobId == _terminalCatchUpInFlight || jobId == _lastRecoveredTerminalCatchUp || jobId == _lastSettledIncompleteCatchUp)))
        {
            return;
        }
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);

        // From the moment the reporting job stops counting as an owner until routing has asked for its successor, the
        // handover itself owns catch-up. The watchdog interleaves with this call and must not rescue in that window.
        _catchUpHandoversInFlight++;
        InvalidateLagGauge();
        _catchUpHandoversSettled ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        _catchUpOwnershipEpoch++;
        try
        {
            await HandOverCaughtUpJob(jobId, lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);
        }
        finally
        {
            if (--_catchUpHandoversInFlight == 0 && _catchUpHandoversSettled is { } settled)
            {
                _catchUpHandoversSettled = null;
                settled.SetResult();
                ArmLiveHandoff();
            }
        }
    }

    /// <inheritdoc/>
    public Task PartitionCaughtUp(Key partition, EventSequenceNumber lastHandledEventSequenceNumber) =>
        PartitionCaughtUp(partition, lastHandledEventSequenceNumber, EventSequenceNumber.Unavailable);

    /// <inheritdoc/>
    /// <remarks>
    /// Events the observer's filters exclude are read but never handled. Whether the partition needs another
    /// catch-up is therefore decided from the furthest event read, so trailing excluded events do not start a
    /// catch-up that reads them again, while only the handled events count as handled.
    /// </remarks>
    public Task PartitionCaughtUp(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber) =>
        PartitionCaughtUp(partition, lastHandledEventSequenceNumber, lastScannedEventSequenceNumber, null);

    /// <inheritdoc/>
    public async Task PartitionCaughtUp(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, ulong? ownershipEpoch)
    {
        if (IsRetired || _removed || IgnoresStaleRelease(ClaimHolderKind.PartitionCatchUp, partition, ownershipEpoch)) return;
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        Skips.Completing(partition, FurthestOf(lastHandledEventSequenceNumber, lastScannedEventSequenceNumber));
        logger.PartitionCaughtUp(partition, lastHandledEventSequenceNumber);
        ShadowHandOverPartition(partition, ClaimHolderKind.PartitionCatchUp);
        ReleaseCatchUpHold(partition);
        var start = ownershipEpoch is null ? null : TakePartitionReadStart(partition, _ => _.CatchUpEpoch == ownershipEpoch);
        RecordPartitionResult(partition, lastHandledEventSequenceNumber, start);
        var through = FurthestOf(lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);
        RecordCatchUpSkipReach(partition, through);
        CompleteHeldBackDelivery(partition, through);

        // A hold that was there before this read may skip this partition's events, so only one taken during the read owns the follow-up.
        var heldBeforeReading = IsHeldByCatchUp(partition);
        await AdvanceThroughPartitionResults(partition, lastHandledEventSequenceNumber);
        if (IsRetired || _removed) return;
        if ((!heldBeforeReading && IsHeldByCatchUp(partition)) || State.ReplayingPartitions.Contains(partition))
        {
            await WriteStateAsync();
            return;
        }

        if (!await DrainCatchUpPartitionReplay(partition, through.IsActualValue ? through.Next() : EventSequenceNumber.First))
        {
            await WriteStateAsync();
            if (IsRetired || _removed) return;

            // A catch-up from the first event that read nothing has no position to report, but an event may have been held back while it ran.
            await StartCatchupJobIfNeeded(partition, through, fromStartWhenNothingRead: true);
        }
        EvaluateSuspectedSkips();
    }

    static EventSequenceNumber FurthestOf(EventSequenceNumber lastHandled, EventSequenceNumber lastScanned)
    {
        if (!lastScanned.IsActualValue)
        {
            return lastHandled;
        }

        return !lastHandled.IsActualValue || lastScanned > lastHandled ? lastScanned : lastHandled;
    }

    /// <summary>
    /// Remembers which partitions the reader of the observer-wide catch-up that runs is told to leave out.
    /// </summary>
    /// <param name="partitions">The partitions it is told to leave out.</param>
    /// <remarks>
    /// A partition can fail after the catch-up was stamped and before its reader asks. Others ask as well, which can only leave a
    /// partition out that was read: a late discard notice for it is then repaired once more, but never lost.
    /// </remarks>
    void NoteCatchUpExclusions(IEnumerable<Key> partitions)
    {
        if (_preparingCatchUpFrom is not null) _leftOutOfCatchUp.UnionWith(partitions);
    }

    async Task AcquireOrAdoptCatchUp()
    {
        if (IsRetired || _removed || _isFastForwarding) return;
        TakeOverOwedRouting();
        _isPreparingCatchup = true;
        _catchUpPreparations++;
        _preparingCatchUpFrom = null;
        _preparingCatchUpTail = null;
        _preparingCatchUpHandedOver = false;
        InvalidateLagGauge();
        using var scope = logger.BeginObserverScope(State.Identifier, _observerKey);

        if (await AdoptedPendingCatchUpJob() || IsRetired || _removed) return;
        if (_walkingEveryPartition) ResetRegisteredCatchUp();

        if (State.RunningState == ObserverRunningState.Replaying)
        {
            logger.SkippingCatchUpBecauseObserverIsReplaying();
            _isPreparingCatchup = false;
            NotePreparationEnded();
            await RepairMissedDeliveries();
            return;
        }

        using var admission = await AdmitCatchUpOrDefer();
        if (admission is null) return;
        await SkipProductionHistoryOfRehearsal();

        // Another catch-up may have started acquiring while this one awaited its admission. Starting a second job would take
        // the observer-wide claim from the first, whose registration of its scope is then refused.
        while (_pendingCatchUpAcquisition is not null)
        {
            if (await AdoptedPendingCatchUpJob() || IsRetired || _removed) return;
        }

        // Set in the same turn as the check above, so a catch-up interleaving with this one finds it and adopts its outcome.
        var acquisition = new TaskCompletionSource<JobId>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingCatchUpAcquisition = acquisition.Task;
        _catchUpOwnershipEpoch++;
        ExcludeRefusedCatchUpJob();
        _refusedCatchUpJobs.Clear();
        _acquiredCatchUpJob = JobId.NotSet;
        _acquiredCatchUpEpoch = null;
        _registeredBeforeAcquisition = _registeredCatchUpJob;
        var jobId = JobId.NotSet;
        CatchUpSkipRound? skipRound = null;
        try
        {
            var stampedEpoch = default(ulong?);
            await LiveDeliveriesSettled();
            jobId = await AcquireCatchUpJob(epoch => _acquiredCatchUpEpoch = stampedEpoch = epoch, round => skipRound = round);
            ClaimCatchUpJob(jobId, stampedEpoch);
            if (jobId != JobId.NotSet) _acquiredCatchUpJob = jobId;
            else await AbandonCatchUpSkipRound(skipRound);
        }
        catch
        {
            // Routing here would be lost when routing itself asked for the catch-up, as the failure ends its transition. The
            // preparation is left to the recovery every failed start has, which must not take the refused job as its owner.
            ExcludeRefusedCatchUpJob();
            await AbandonCatchUpSkipRound(skipRound);
            throw;
        }
        finally
        {
            if (_pendingCatchUpAcquisition == acquisition.Task)
            {
                _pendingCatchUpAcquisition = null;
            }

            // A failed acquisition hands waiters no job, so they acquire one themselves rather than inherit the failure.
            acquisition.SetResult(jobId);
        }
    }

    async Task RefuseCatchUpRegistration(JobId jobId, ulong? ownershipEpoch)
    {
        var claim = _shadowClaims.ObserverWide;
        logger.CatchUpRegistrationRefused(jobId, ownershipEpoch, claim?.Holder, claim?.Epoch.Value, claim?.Job);
        if (jobId == JobId.NotSet) return;

        _refusedCatchUpJobs.Add(jobId);

        // The job runs before the call starting it returns, and that call may fail. The claim it was stamped with identifies it.
        if (_acquiredCatchUpJob == JobId.NotSet && ownershipEpoch is not null && ownershipEpoch == _acquiredCatchUpEpoch)
        {
            _acquiredCatchUpJob = jobId;
        }

        await RecoverRefusedCatchUp();
    }

    /// <summary>
    /// Keeps a refused job nobody has recovered from yet from being taken as an owner while it is still listed as running.
    /// </summary>
    void ExcludeRefusedCatchUpJob()
    {
        if (_refusedCatchUpJobs.Remove(_acquiredCatchUpJob)) RememberConcludedCatchUpJob(_acquiredCatchUpJob);
    }

    /// <summary>
    /// Routes the observer again when the job its latest catch-up acquired was refused its scope.
    /// </summary>
    /// <remarks>
    /// The refused job stops without reporting back, so nothing else ends the preparation it was acquired for. An
    /// acquisition in flight, or a job that registered since, decides instead. The refused job may still be listed as
    /// running, so it is excluded like one that concluded, which also keeps it from being recovered from twice.
    /// </remarks>
    /// <returns>Awaitable task.</returns>
    async Task RecoverRefusedCatchUp()
    {
        var hasNewerRegistration = _registeredCatchUpJob != JobId.NotSet && _registeredCatchUpJob != _registeredBeforeAcquisition;
        if (_catchUpsInFlight > 0 || !_isPreparingCatchup || hasNewerRegistration || !_refusedCatchUpJobs.Remove(_acquiredCatchUpJob)) return;
        if (IsCatchUpEnded() || State.RunningState == ObserverRunningState.Replaying) return;

        RememberConcludedCatchUpJob(_acquiredCatchUpJob);
        await AbandonCatchUpSkipRound(_catchUpSkipRound);
        _isPreparingCatchup = false;
        NotePreparationEnded();
        await ContinueAfterCatchUpLap(await NoteCatchUpLap(false));
    }

    async Task UndoRefusedCatchUpRegistration(int registrationVersion, Key[] added)
    {
        // A newer registration owns the scope now. Partition jobs that claimed a key while the write was in
        // flight own their own holds and must not be undone either.
        if (registrationVersion != _catchUpRegistrationVersion) return;
        ResetRegisteredCatchUp();
        foreach (var partition in added)
        {
            if (_shadowClaims.ClaimFor(partition)?.Holder != ClaimHolderKind.PartitionCatchUp) ReleaseCatchUpHold(partition);
        }

        QueueRecoveriesReleasedByCatchUp();

        InvalidateLagGauge();
        if (added.Length > 0 && !IsRetired && !_removed) await WriteStateAsync();
    }

    void ResetRegisteredCatchUp()
    {
        _registeredCatchUpJob = JobId.NotSet;
        _walkingEveryPartition = false;
        _catchUpWalkConcluded = false;
    }

    bool CanRegisterCatchUp(JobId jobId, ulong? ownershipEpoch)
    {
        if (IsCatchUpEnded() || State.RunningState == ObserverRunningState.Replaying || _concludedCatchUpJobs.Contains(jobId)) return false;
        if (_shadowClaims.ObserverWide is { Holder: ClaimHolderKind.ObserverReplay }) return false;
        if (jobId == JobId.NotSet) return ownershipEpoch is null && _registeredCatchUpJob == JobId.NotSet;

        return MatchesCatchUpClaim(jobId, ownershipEpoch);
    }

    bool MatchesCatchUpClaim(JobId jobId, ulong? ownershipEpoch)
    {
        if (_shadowClaims.ObserverWide is not { Holder: ClaimHolderKind.ObserverCatchUp } claim)
        {
            return ownershipEpoch is null && (_registeredCatchUpJob == JobId.NotSet || _registeredCatchUpJob == jobId);
        }

        return ownershipEpoch is ulong epoch
            ? claim.Epoch.Value == epoch && (claim.Job is null || claim.Job == jobId)
            : claim.Job == jobId;
    }

    bool IsHeldByCatchUp(Key partition) => State.CatchingUpPartitions.Contains(partition) || _walkingEveryPartition;

    async Task<ISet<Key>> PartitionHoldsReleasableAfterCatchUp()
    {
        if (State.CatchingUpPartitions.Count == 0) return new HashSet<Key>();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var partitions = State.CatchingUpPartitions.ToArray();
            var version = CurrentPartitionHoldsVersion();
            try
            {
                var result = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetOutstandingJobs();
                if (!result.TryGetResult(out var jobs)) return HoldsRegisteredByObserverCatchUp();
                if (version != CurrentPartitionHoldsVersion()) continue;

                var owned = jobs.PartitionsHeldBy<CatchUpObserverPartitionRequest>(_observerKey, DateTimeOffset.UtcNow, State);
                return partitions.Where(partition => !owned.Contains(partition) && !_ownerlessCatchUps.Contains(partition)).ToHashSet();
            }
            catch (Exception)
            {
                return HoldsRegisteredByObserverCatchUp();
            }
        }

        return HoldsRegisteredByObserverCatchUp();
    }

    /// <summary>
    /// Finds the partitions held for the observer-wide catch-up from the claims alone, for when its jobs can not be looked up.
    /// </summary>
    /// <returns>The held partitions without a partition catch-up of their own; empty when the claims can not tell.</returns>
    /// <remarks>
    /// Keeping these holds after the catch-up has handed over would make them look like lost partition catch-ups, and every
    /// one of them would be recorded as failed although nothing is missing (#7054).
    /// </remarks>
    HashSet<Key> HoldsRegisteredByObserverCatchUp() =>
        _claimsTrusted && _shadowClaims.ObserverWide is { Holder: ClaimHolderKind.ObserverCatchUp }
            ? State.CatchingUpPartitions
                .Where(partition => _shadowClaims.ClaimFor(partition)?.Holder != ClaimHolderKind.PartitionCatchUp && !_ownerlessCatchUps.Contains(partition))
                .ToHashSet()
            : [];

    async Task HandOverCaughtUpJob(JobId jobId, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber)
    {
        // The job reports back before it is finalized, so it is still listed as running while routing decides
        // whether the observer is behind. Finding it there must not count as an owner: it has done its work and will
        // never report back again, which would leave an event appended at that boundary without anyone to handle it.
        // Only the job reporting back is excluded - any other catch-up job, such as one started after it was
        // finalized, is still live and still owns its work. Recorded before anything is awaited, so a catch-up
        // interleaving with this call already sees it.
        // Until the job's position is applied, a catch-up that excludes it would start over what it already handled.
        RememberConcludedCatchUpJob(jobId);
        var epoch = _catchUpOwnershipEpoch;
        var subscription = _subscription;
        BeginCatchUpConclusion();
        bool? concluded;
        try
        {
            concluded = await ApplyCatchUpConclusion(jobId, lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);
        }
        finally
        {
            EndCatchUpConclusion();
            await ApplyPendingPartitionFailureQuarantine();
        }

        if (concluded is not bool madeProgress || _isFastForwarding) return;

        await FinishAppliedCatchUpConclusion();
        var settleInObserving = await NoteCatchUpLap(madeProgress);

        // Only a lap that reports a fully scanned position can hand over the cursor. An incomplete or
        // legacy conclusion still goes through the existing recovery path.
        if (madeProgress && lastScannedEventSequenceNumber.IsActualValue && await TryOweLiveHandoff(epoch, subscription)) return;
        await ContinueAfterCatchUpLap(settleInObserving);
    }

    async Task FinishAppliedCatchUpConclusion()
    {
        await DrainCatchUpPartitionReplays();
        QueueUnownedHeldBackDeliveries();
        await EvaluateAndRepairMissedDeliveries();
        Skips.ClearJobReported();
        await WriteStateAsync();
        _isPreparingCatchup = false;
    }

    /// <summary>
    /// Applies the position a concluded catch-up job reached.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> of the job that concluded.</param>
    /// <param name="lastHandledEventSequenceNumber">The last handled event sequence number the concluded job reports.</param>
    /// <param name="lastScannedEventSequenceNumber">The last scanned event sequence number the concluded job reports.</param>
    /// <param name="storedConclusion">The stored state of the concluded job when it is settled without its own report; null when the job reports.</param>
    /// <returns>Whether the lap made progress; null if a newer catch-up owns what the job concluded.</returns>
    async Task<bool?> ApplyCatchUpConclusion(
        JobId jobId,
        EventSequenceNumber lastHandledEventSequenceNumber,
        EventSequenceNumber lastScannedEventSequenceNumber,
        JobStateWithLastHandledEvent? storedConclusion = null)
    {
        var skipRound = _catchUpSkipRound;
        var registrationVersion = _catchUpRegistrationVersion;
        if (await AdoptReplayWhoseStartWasNotConfirmed()) return null;

        var releasable = await PartitionHoldsReleasableAfterCatchUp();
        var releasableClaims = releasable.ToDictionary(partition => partition, _shadowClaims.ClaimFor);
        var claim = _shadowClaims.ObserverWide;
        var keepsClaimedHolds = !_claimsTrusted || claim is { Holder: ClaimHolderKind.ObserverCatchUp };

        var job = storedConclusion;
        if (!lastScannedEventSequenceNumber.IsActualValue && jobId != JobId.NotSet)
        {
            if (CatchUpConclusionSuperseded(jobId, registrationVersion)) return null;

            var fallback = skipRound?.From ?? claim?.ResumePosition ?? _preparingCatchUpFrom ?? EventSequenceNumber.First;
            try
            {
                job ??= await ReadConcludingCatchUpJob(jobId);
            }
            catch (Exception) when (!CatchUpConclusionSuperseded(jobId, registrationVersion) && claim == _shadowClaims.ObserverWide)
            {
                // Keep the range readable if the job fails and the watchdog starts another walk instead of retrying this conclusion.
                if (fallback.IsActualValue && fallback < State.NextEventSequenceNumber)
                {
                    RewindCursorTo(fallback);
                    await WriteStateAsync();
                }
                throw;
            }
            if (CatchUpConclusionSuperseded(jobId, registrationVersion) || claim != _shadowClaims.ObserverWide) return null;

            var request = job?.Request as CatchUpObserverRequest;
            if (IgnoresStaleRelease(ClaimHolderKind.ObserverCatchUp, null, request?.OwnershipEpoch, jobId)) return null;

            // Without an epoch, an older job's late callback may deliver again after reactivation; this activation still deduplicates it.
            if (storedConclusion is null && claim is null && request is { OwnershipEpoch: not null } && IsObsolete(request)) return null;
            if (job?.IncompletePartitionsOverflowed != false)
            {
                if (job is null) logger.CatchUpConclusionJobNotFound(jobId, _observerKey);
                var from = request?.FromEventSequenceNumber ?? fallback;

                // Rewind before releasing the claim (which persists state). A crash after release must leave the range to the next walk.
                if (from.IsActualValue) RewindCursorTo(from);
                _walkingEveryPartition = true;
            }
        }

        // A job whose claim has passed to a newer catch-up concluded nothing the newer one owns: its holds, cursor,
        // preparation and routing all belong to the newer job, which reports back on its own.
        var incomplete = job?.IncompletePartitions;
        var retainClaimDuringSettlement = !lastScannedEventSequenceNumber.IsActualValue &&
            job is { IncompletePartitionsOverflowed: false } && incomplete is { Count: > 0 };
        if (retainClaimDuringSettlement) _terminalCatchUpFence = claim;
        else if (!await ShadowHandOverCaughtUpObserverWide(jobId)) return null;
        if (!lastScannedEventSequenceNumber.IsActualValue && jobId != JobId.NotSet && CatchUpConclusionSuperseded(jobId, registrationVersion)) return null;

        // A job can disappear from the listing without settling its partition. Its claim keeps the hold even
        // if routing has not seen the loss yet. The wide job may only release its own registrations. Without a claim
        // of its own, any state write gave those registrations partition claims too, so the claims can not tell. A hold
        // whose partition job disappeared unseen is then released as well. Only a job from before 19.124.0 gets here.
        // Claims that could not be restored keep every hold: a partition reported as failed is better than skipped events.
        if (keepsClaimedHolds)
        {
            releasable.ExceptWith(releasable.Where(HasPartitionCatchUpClaim).ToArray());
        }

        var previousCursor = State.NextEventSequenceNumber;
        var madeProgress = CatchUpMadeProgress(lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);
        if (retainClaimDuringSettlement && !keepsClaimedHolds)
        {
            // A replay that failed to start took the observer-wide claim, and state writes since then gave every registration a
            // partition claim. Taking those for owners would leave out the listed partitions and end the finished ones as lost.
            // A claim granted while the job was read belongs to newer work and keeps its hold.
            releasable.ExceptWith(releasable.Where(partition => _shadowClaims.ClaimFor(partition) != releasableClaims[partition]).ToArray());
            foreach (var partition in releasable)
            {
                ShadowHandOverPartition(partition, ClaimHolderKind.PartitionCatchUp);
            }

            State = State with
            {
                PartitionClaims = State.PartitionClaims?.Where(_ => _.Holder != ClaimHolderKind.PartitionCatchUp || !releasable.Contains(_.Partition)).ToArray()
            };
        }

        State.CatchingUpPartitions.ExceptWith(releasable);
        _partitionHoldsVersion++;

        if (!lastScannedEventSequenceNumber.IsActualValue && jobId != JobId.NotSet)
        {
            if (job?.IncompletePartitionsOverflowed != false)
            {
                await RestartIncompleteCatchUp(routeToObserving: storedConclusion is null);
                return null;
            }

            if (incomplete is { Count: > 0 })
            {
                var from = (job.Request as CatchUpObserverRequest)?.FromEventSequenceNumber ?? incomplete.Min(partition => partition.StartEventSequenceNumber)!;
                skipRound = AddIncompleteCatchUpPartitions(jobId, from, incomplete);
            }
            else if (job.IncompletePartitions is null)
            {
                logger.CatchUpConclusionHasNoIncompletePartitions(jobId, _observerKey);
            }
        }

        // A stale report changes nothing the newer catch-up owns. Only a catch-up whose every step completed reports a scanned
        // position; otherwise a step may have stopped before events that another step passed.
        var walkEnd = FurthestOf(lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);
        CatchUpCoverage? coverage = null;
        if (_preparingCatchUpFrom is { } roundFrom && lastScannedEventSequenceNumber.IsActualValue &&
            CoveredThrough(walkEnd) is { IsActualValue: true } through)
        {
            coverage = new(roundFrom, through, _leftOutOfCatchUp);
            _lastCatchUpCoverage = coverage;
        }

        // A claim, reminder, or unrelated turn can persist observer state during settlement. Do not publish the
        // concluded position until the skipped keys have another owner, including a durable deferral when disconnected.
        await FinishCatchUpSkips(skipRound, walkEnd);
        if (skipRound is not null && (!CanSettleCatchUpSkips() || registrationVersion != _catchUpRegistrationVersion || ReferenceEquals(skipRound, _catchUpSkipRound))) return null;
        if (retainClaimDuringSettlement)
        {
            // Intermediate claim/deferral writes still name this job. After a crash the list can be read again,
            // and any partition already given its own durable owner is left to that owner.
            if (claim != _shadowClaims.ObserverWide) return null;
            if (!await ShadowHandOverCaughtUpObserverWide(jobId)) return null;
        }

        _preparingCatchUpFrom = null;
        _preparingCatchUpHandedOver = true;
        Skips.RoundConcluded(walkEnd);
        Skips.PreparationEnded();
        HandleNewLastHandledEvent(lastHandledEventSequenceNumber);
        QueueRecoveriesReleasedByCatchUp();
        _registeredCatchUpJob = JobId.NotSet;
        _catchUpWalkConcluded = true;
        if (HasScannedUpToNext(lastScannedEventSequenceNumber))
        {
            State = State with { NextEventSequenceNumber = lastScannedEventSequenceNumber.Next() };
        }

        // Only an accepted conclusion settles them, once every partition it left out has another owner.
        if (coverage is not null) SettleDiscardNotices(coverage);

        LogCatchUpConclusion(jobId, previousCursor, lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);
        return madeProgress;
    }

    async Task<JobStateWithLastHandledEvent?> ReadConcludingCatchUpJob(JobId jobId)
    {
        var read = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.Read<JobStateWithLastHandledEvent>(jobId);
        if (read.TryGetError(out var error) && error == Cratis.Choreography.Storage.Jobs.JobError.NotFound) return null;
        read.RethrowError();
        if (read.TryGetResult(out var job)) return job;
        throw new InvalidOperationException($"Could not read catch-up job {jobId} for observer {_observerKey}: {error}.");
    }

    bool CatchUpConclusionSuperseded(JobId jobId, int registrationVersion) =>
        IsCatchUpEnded() || IsOwnedByObserverReplay() || registrationVersion != _catchUpRegistrationVersion ||
        (_registeredCatchUpJob != JobId.NotSet && _registeredCatchUpJob != jobId) ||
        IgnoresStaleRelease(ClaimHolderKind.ObserverCatchUp, null, null, jobId);

    /// <summary>
    /// Lets a replay own every event when its start threw although its job was created, for example because the answer was lost.
    /// </summary>
    /// <returns>True if the replay owns the observer, so that a concluded catch-up has nothing left to settle.</returns>
    /// <remarks>
    /// Settling beside that job would deliver events twice, and leaving the replay state would release the claim it runs under.
    /// Once the observer is recorded as replaying, the watchdog starts the replay again if its job is gone. That also makes it
    /// safe to assume the job exists when the jobs can not be looked up: the replay was asked for.
    /// </remarks>
    async Task<bool> AdoptReplayWhoseStartWasNotConfirmed()
    {
        if (!IsUnconfirmedReplay() || _shadowClaims.ObserverWide is not { Holder: ClaimHolderKind.ObserverReplay } claim) return false;

        var exists = true;
        try
        {
            var lookup = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetOutstandingJobsOf<IReplayObserver>();
            if (lookup.TryGetResult(out var jobs))
            {
                exists = jobs.Any(job =>
                    job.Request is ReplayObserverRequest request &&
                    request.ObserverKey == _observerKey &&
                    request.OwnershipEpoch == claim.Epoch.Value);
            }
        }
        catch (Exception exception)
        {
            logger.UnconfirmedReplayLookupFailed(_observerKey, exception);
        }

        // The replay may have completed, or other work may have taken over, while the jobs were looked up.
        if (!exists || !IsUnconfirmedReplay() || claim != _shadowClaims.ObserverWide) return false;

        logger.AdoptingUnconfirmedReplay(_observerKey);
        ClearCatchUpSkips();
        State = State with { IsReplaying = true };
        await WriteStateAsync();
        return true;
    }

    bool IsUnconfirmedReplay() => State.RunningState == ObserverRunningState.Replaying && !IsOwnedByObserverReplay();

    async Task RestartIncompleteCatchUp(bool routeToObserving)
    {
        ClearCatchUpSkips();
        _preparingCatchUpFrom = null;
        _preparingCatchUpHandedOver = true;
        _isPreparingCatchup = false;
        NotePreparationEnded();
        _registeredCatchUpJob = JobId.NotSet;
        _walkingEveryPartition = true;
        _catchUpWalkConcluded = true;
        QueueRecoveriesReleasedByCatchUp();

        _restartingIncompleteCatchUp = true;
        var delay = RecordCatchUpRestartBackoff();
        ScheduleDeferredCatchUpRetry(delay);
        await WriteStateAsync();
        if (routeToObserving) await TransitionTo<Observing>();
    }

    /// <summary>
    /// Gets whether a partition is claimed by a catch-up of its own.
    /// </summary>
    /// <param name="partition">The partition to check.</param>
    /// <returns>True if either the stored state or the ledger has the claim.</returns>
    /// <remarks>
    /// While writing is suspended only the ledger has a new claim; after a failed restore only the stored state has the old ones.
    /// </remarks>
    bool HasPartitionCatchUpClaim(Key partition) =>
        PartitionCatchUpClaim(State, partition) is not null ||
        _shadowClaims.ClaimFor(partition)?.Holder == ClaimHolderKind.PartitionCatchUp;

    void LogCatchUpConclusion(JobId jobId, EventSequenceNumber previousCursor, EventSequenceNumber lastHandled, EventSequenceNumber lastScanned)
    {
        try
        {
            logger.CatchUpCursorApplied(_observerKey, GrainContext?.ActivationId, jobId, previousCursor, State.NextEventSequenceNumber, lastHandled, lastScanned);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Diagnostics must not interrupt handover.
        }
    }

    async Task ContinueAfterCatchUpLap(bool settleInObserving)
    {
        if (IsCatchUpEnded()) return;

        if (settleInObserving)
        {
            await SettleCatchUpInObserving();
        }
        else
        {
            await TransitionTo<Routing>();
        }
    }

    /// <summary>
    /// Gets whether the observer moved past anything it had not already handled or read.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The last handled event sequence number the concluded job reports.</param>
    /// <param name="lastScannedEventSequenceNumber">The last scanned event sequence number the concluded job reports.</param>
    /// <returns>True if the lap made progress.</returns>
    bool CatchUpMadeProgress(EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber) =>
        (lastHandledEventSequenceNumber.IsActualValue &&
            (!State.LastHandledEventSequenceNumber.IsActualValue || lastHandledEventSequenceNumber > State.LastHandledEventSequenceNumber)) ||
        HasScannedUpToNext(lastScannedEventSequenceNumber) ||
        HasScannedFromStart(lastScannedEventSequenceNumber);

    /// <summary>
    /// Gets whether the round read anything from where it started. Live delivery to other partitions may have moved the observer past it meanwhile.
    /// </summary>
    /// <param name="lastScannedEventSequenceNumber">The last scanned event sequence number the concluded job reports.</param>
    /// <returns>True if it did.</returns>
    bool HasScannedFromStart(EventSequenceNumber lastScannedEventSequenceNumber) =>
        lastScannedEventSequenceNumber.IsActualValue && _preparingCatchUpFrom is { IsActualValue: true } from && lastScannedEventSequenceNumber >= from;

    /// <summary>
    /// Gets the last event a concluded round is known to have read for every partition.
    /// </summary>
    /// <param name="furthest">The furthest position the round reports.</param>
    /// <returns>The last event; unavailable when that is not known.</returns>
    /// <remarks>
    /// A walk reads in sequence order. Otherwise the position is the furthest of steps that each read their own partition, and says
    /// nothing about the others when the job was prepared without a common end, by an older server. Whatever was in the sequence
    /// before the job started was there for every step (#7339).
    /// </remarks>
    EventSequenceNumber CoveredThrough(EventSequenceNumber furthest)
    {
        if (_walkingEveryPartition || !furthest.IsActualValue) return furthest;
        if (_preparingCatchUpTail is not { IsActualValue: true } tail) return EventSequenceNumber.Unavailable;
        return furthest < tail ? furthest : tail;
    }

    bool HasScannedUpToNext(EventSequenceNumber lastScannedEventSequenceNumber) =>
        lastScannedEventSequenceNumber.IsActualValue &&
            (!State.NextEventSequenceNumber.IsActualValue || State.NextEventSequenceNumber <= lastScannedEventSequenceNumber);

    /// <summary>
    /// Records the outcome of a concluded catch-up lap.
    /// </summary>
    /// <param name="madeProgress">Whether the lap moved the observer forward.</param>
    /// <returns>True if the observer should settle into observing rather than route again immediately.</returns>
    /// <remarks>
    /// A lap that moved nothing reaches the same verdict when routed again, so it neither resets the consecutive
    /// recovery count nor gets to start the next lap right away: from the second consecutive one the observer settles
    /// into observing and the watchdog retries once an exponentially growing backoff has elapsed. When that lap would
    /// settle while events of the observer's types still exist from where it is, a few short retries come first (#5351):
    /// they hold the observer in observing for the length of the retry delay and are not counted towards the backoff.
    /// </remarks>
    async Task<bool> NoteCatchUpLap(bool madeProgress)
    {
        CancelShortCatchUpRetry();
        if (madeProgress)
        {
            _catchupRecoveryAttempts = 0;
            _zeroWorkCatchUps = 0;
            _shortCatchUpRetries = 0;
            _lastQueueRejoin = null;
            _catchUpBackoffUntil = default;
            return false;
        }

        _metrics?.ZeroWorkCatchUp();
        if (_zeroWorkCatchUps + 1 >= MinimumZeroWorkLapsBeforeBackingOff && await ScheduleShortCatchUpRetry())
        {
            return true;
        }

        if (_zeroWorkCatchUps + 1 < MinimumZeroWorkLapsBeforeBackingOff)
        {
            logger.CatchUpProducedNoWork(++_zeroWorkCatchUps);
            return false;
        }

        RecordCatchUpRestartBackoff();
        return true;
    }

    TimeSpan RecordCatchUpRestartBackoff()
    {
        logger.CatchUpProducedNoWork(++_zeroWorkCatchUps);
        var exponent = Math.Clamp(_zeroWorkCatchUps - MinimumZeroWorkLapsBeforeBackingOff, 0, 10);
        var backoff = TimeSpan.FromTicks(Math.Min(_catchUpBackoffBase.Ticks << exponent, _catchUpBackoffCap.Ticks));
        _catchUpBackoffUntil = DateTimeOffset.UtcNow + backoff;
        return backoff;
    }

    void CancelShortCatchUpRetry()
    {
        _shortCatchUpRetryTimer?.Dispose();
        _shortCatchUpRetryTimer = null;
    }

    /// <summary>
    /// Schedules a short retry of a catch-up that moved nothing, when events of the observer's types exist from where it is.
    /// </summary>
    /// <returns>True if a retry was scheduled; false to use the zero-work backoff.</returns>
    /// <remarks>
    /// The decision is read from the event sequence storage, the same lookup the watchdog uses, with the types the
    /// observer is subscribed with. A failed lookup is not an answer: the zero-work backoff applies as before.
    /// The observer settles in observing for the delay, so the pending retry keeps the backoff mechanics - and the
    /// watchdog - as the fallback if the timer never fires.
    /// </remarks>
    async Task<bool> ScheduleShortCatchUpRetry()
    {
        var next = State.NextEventSequenceNumber;
        var epoch = _catchUpOwnershipEpoch;
        var waiting = await FindEventWaitingForCatchUp();
        if (waiting is null) return false;
        if (!waiting.IsActualValue)
        {
            _shortCatchUpRetries = 0;
            return false;
        }

        // CaughtUp interleaves, so catch-up may have changed hands while the lookup was awaited. This lap is obsolete then.
        if (epoch != _catchUpOwnershipEpoch) return false;

        if (_shortCatchUpRetries >= _shortCatchUpRetryDelays.Length)
        {
            logger.StaleCatchUpRetriesExhausted(_shortCatchUpRetries, next);
            return false;
        }

        var delay = _shortCatchUpRetryDelays[_shortCatchUpRetries++];
        logger.RetryingStaleCatchUp(next, _shortCatchUpRetries, delay);
        _catchUpBackoffUntil = DateTimeOffset.UtcNow + delay;
        CancelShortCatchUpRetry();
        _shortCatchUpRetryTimer = this.RegisterGrainTimer(
            cancellationToken => RetryCatchUpAfterDelay(epoch, cancellationToken),
            new GrainTimerCreationOptions { DueTime = delay, Period = Timeout.InfiniteTimeSpan });
        return true;
    }

    async Task RetryCatchUpAfterDelay(int ownershipEpoch, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;

        CancelShortCatchUpRetry();
        if (!CanRetryCatchUp(ownershipEpoch)) return;

        _catchUpBackoffUntil = default;
        await TransitionTo<Routing>();
    }

    void ScheduleDeferredCatchUpRetry(TimeSpan delay)
    {
        var epoch = _catchUpOwnershipEpoch;
        CancelShortCatchUpRetry();
        _shortCatchUpRetryTimer = this.RegisterGrainTimer(
            cancellationToken => RetryDeferredCatchUp(epoch, cancellationToken),
            new GrainTimerCreationOptions { DueTime = delay, Period = Timeout.InfiniteTimeSpan });
    }

    async Task RetryDeferredCatchUp(int ownershipEpoch, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;

        CancelShortCatchUpRetry();

        // The observer settles in observing after it was deferred; anywhere else the watchdog is the fallback.
        if (!CanRetryCatchUp(ownershipEpoch) || await GetCurrentState() is not Observing) return;

        _catchUpBackoffUntil = default;
        await TransitionTo<Routing>();
    }

    bool CanRetryCatchUp(int ownershipEpoch) =>
        IsObservingOwnedCatchUp(ownershipEpoch) && State.RunningState != ObserverRunningState.Replaying && _subscription.IsSubscribed;

    bool IsObservingOwnedCatchUp(int ownershipEpoch) =>
        !IsCatchUpEnded() && ownershipEpoch == _catchUpOwnershipEpoch;

    bool IsCatchUpEnded() => IsRetired || _removed || IsQuarantined;

    /// <summary>
    /// Waits for any catch-up job acquisition already in flight and adopts the job it produced.
    /// </summary>
    /// <returns>True if a live job from an acquisition in flight now owns catch-up; false if this catch-up must acquire one.</returns>
    /// <remarks>
    /// A job that has already concluded - one adopted by a lookup that ran before it reported back - or no job at all
    /// does not own anything, so the waiting catch-up goes on to acquire one itself.
    /// </remarks>
    async Task<bool> AdoptedPendingCatchUpJob()
    {
        var pending = _pendingCatchUpAcquisition;
        while (pending is not null)
        {
            var jobId = await pending;
            if (jobId != JobId.NotSet && !_concludedCatchUpJobs.Contains(jobId))
            {
                logger.AdoptingPendingCatchUpJob(jobId);
                if (_registeredCatchUpJob == jobId) _isPreparingCatchup = false;
                return true;
            }

            pending = _pendingCatchUpAcquisition == pending ? null : _pendingCatchUpAcquisition;
        }

        return false;
    }

    /// <summary>
    /// Records the catch-up job acquired in the observer-wide claim.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> acquired; <see cref="JobId.NotSet"/> if none was.</param>
    /// <param name="stampedEpoch">The epoch a newly started job was stamped with; null if the job was adopted, resumed or runs unchecked.</param>
    /// <remarks>
    /// A job started under a granted claim is attached to it. Any other job is recorded in a claim of its own, as before
    /// claims were enforced, unless a catch-up claim is already held - granting over it would leave a resumed or adopted
    /// job carrying an epoch no longer held - or a replay holds the observer, which catch-up never takes over.
    /// </remarks>
    void ClaimCatchUpJob(JobId jobId, ulong? stampedEpoch)
    {
        if (stampedEpoch is ulong epoch)
        {
            if (jobId != JobId.NotSet) AttachObserverWideJob(epoch, jobId);
            return;
        }

        var holder = _shadowClaims.ObserverWide?.Holder;
        if (holder is not ClaimHolderKind.ObserverCatchUp and not ClaimHolderKind.ObserverReplay)
        {
            ShadowGrantObserverWide(ClaimHolderKind.ObserverCatchUp, jobId, State.NextEventSequenceNumber);
        }
    }

    async Task<JobId> AcquireCatchUpJob(Action<ulong?> onStamped, Action<CatchUpSkipRound> onRecordingSkips)
    {
        await ForgetFinishedConcludedCatchUpJobs();
        var subscription = await GetSubscription();
        var mayStart = true;
        return await _jobsManager.StartOrResumeObserverJobReportingDrops<ICatchUpObserver, CatchUpObserverRequest>(
            logger,

            // Created after the lookup, and moved on before the start to where a job that concluded meanwhile reached.
            () => new(_observerKey, Definition.Type, State.NextEventSequenceNumber, subscription.EventTypes) { ReaderScope = subscription.IsSubscribed ? ObserverReaderScope.For(State.SubscribesToAllEvents, subscription.EventTypes) : ReaderScope },
            requestPredicate: null,
            () =>
            {
                logger.FinishingExistingCatchUpJob();
                return Task.CompletedTask;
            },
            () =>
            {
                logger.ResumingCatchUpJob();
                return Task.CompletedTask;
            },
            () =>
            {
                logger.StartCatchUpJob(State.NextEventSequenceNumber, _observerKey);
                return Task.CompletedTask;
            },

            // A stopped job that refuses to resume is nobody's: it will not run, will not finalize, and will never
            // report back, so nothing is ever going to lower the flag again. Leaving it raised makes Handle drop
            // every live event and makes Observing skip its missed-events check, and the watchdog then quarantines
            // the observer for a strand that was only ever a job nobody took. A job that fails to *start* is a
            // different situation and keeps its existing retry-then-quarantine handling.
            () =>
            {
                logger.NoCatchUpJobTookOwnership();
                _isPreparingCatchup = false;
                NotePreparationEnded();
                return RepairMissedDeliveries();
            },
            _concludedCatchUpJobs,
            0,
            null,
            async request =>
            {
                // Read before the start is chosen: a partition that recovers during this read can move the observer, and a catch-up
                // that starts before that would deliver the partition's events again.
                var tail = await _eventSequence.GetTailSequenceNumber();

                // A job that concluded during the lookup was excluded before its position was applied (#6145).
                await CatchUpConclusionsApplied();
                await AbandonCatchUpSkipRound(_catchUpSkipRound);

                // The job may have become terminal while the outstanding-jobs lookup was in flight.
                // Check again at the replacement boundary, before overwriting its durable claim.
                if (!await RecoverTerminalCatchUp(beforeReplacement: true) || IsBackingOffIncompleteCatchUp)
                {
                    mayStart = false;
                    return request;
                }
                request = request with { FromEventSequenceNumber = State.NextEventSequenceNumber };
                _preparingCatchUpFrom = request.FromEventSequenceNumber;
                _leftOutOfCatchUp = [.. Failures.Partitions.Select(_ => _.Partition)];
                _preparingCatchUpTail = tail;
                onRecordingSkips(BeginRecordingCatchUpSkips(request.FromEventSequenceNumber));
                var epoch = await GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, request.FromEventSequenceNumber);
                onStamped(epoch);

                // The observer can also have moved while the claim was stored, for example when a recovery finished its read.
                // The partitions left out follow the new start. The reader has not asked yet, so none it is told to skip are lost.
                request = request with { FromEventSequenceNumber = State.NextEventSequenceNumber };
                _preparingCatchUpFrom = request.FromEventSequenceNumber;
                _leftOutOfCatchUp = [.. Failures.Partitions.Select(_ => _.Partition)];
                return request with { OwnershipEpoch = epoch };
            },
            IsObsolete,
            AdoptRunningCatchUp,
            canStart: () => mayStart,
            isSuperseded: IsSupersededCatchUp);
    }

    /// <summary>
    /// Gets whether the observer ignores what a running catch-up job reports, because its claim belongs to other work.
    /// </summary>
    /// <param name="job">The <see cref="JobState"/> of the running job.</param>
    /// <returns>True if it does; false without a competing claim, since the report is accepted then.</returns>
    bool IsSupersededCatchUp(JobState job)
    {
        var superseded = false;
        GuardShadowClaims(() => superseded = _shadowClaims.IsHeldByOtherWork(ClaimHolderKind.ObserverCatchUp, null, job.Id, (job.Request as CatchUpObserverRequest)?.OwnershipEpoch));
        return superseded;
    }

    /// <summary>
    /// Adopts a catch-up job that is already running.
    /// </summary>
    /// <param name="job">The <see cref="JobState"/> of the running job.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A superseded job is only adopted when the owner of the claim is not running. It is neither stopped nor replaced: the
    /// observer's position may be past events only that job still delivers, so a replacement could skip them (#7081), and one
    /// running next to it would deliver events twice. The observer waits until the job is no longer live.
    /// </remarks>
    Task AdoptRunningCatchUp(JobState job)
    {
        if (IsSupersededCatchUp(job))
        {
            var claim = _shadowClaims.ObserverWide;
            logger.WaitingForSupersededCatchUpJob(job.Id, claim?.Epoch.Value, claim?.Job);
        }

        // Registers nothing for a superseded job, but still ends the preparation when its partitions are already registered.
        return RestoreAdoptedCatchUp(job);
    }

    async Task RestoreClaimedCatchUp()
    {
        if (_shadowClaims.ObserverWide is not { Holder: ClaimHolderKind.ObserverCatchUp, Job: { } jobId }) return;

        // A surviving job can still be running when only the observer reactivates. Restore its scope before
        // subscribing to live delivery, even if routing would find no gap and never try to acquire a catch-up job.
        try
        {
            var jobStorage = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;
            var job = await jobStorage.GetJob(jobId);
            if (job.TryGetError(out var error) && error == Cratis.Choreography.Storage.Jobs.JobError.NotFound) return;
            job.RethrowError();
            if (job.TryGetResult(out var state)) await RestoreAdoptedCatchUp(state);
        }
        catch (Exception exception)
        {
            _terminalCatchUpFence = _shadowClaims.ObserverWide;
            logger.TerminalCatchUpRecoveryFailed(jobId, _observerKey, exception);
        }
    }

    async Task RestoreAdoptedCatchUp(JobState job)
    {
        if (_registeredCatchUpJob == job.Id)
        {
            _isPreparingCatchup = false;
            return;
        }

        if (job.Status is not (JobStatus.StartingSteps or JobStatus.Running or JobStatus.Removing) ||
            job.Request is not CatchUpObserverRequest request || !CanRegisterCatchUp(job.Id, request.OwnershipEpoch))
        {
            return;
        }

        var jobSteps = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).JobSteps;
        var scope = await CatchUpDeliveryScope.Read(jobSteps, job.Id);
        if (scope.WalkingEveryPartition || scope.Partitions.Any())
        {
            await RegisterCatchingUpPartitions(job.Id, request.OwnershipEpoch, scope.Partitions, scope.WalkingEveryPartition);
        }
    }

    async Task StartCatchupJobIfNeeded(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, bool fromStartWhenNothingRead = false)
    {
        // The completed job's partition stays owned until the decision about a successor is made.
        var ownership = Skips.OwnershipTicket(partition);
        try
        {
            await ProbeAndStartCatchupJob(partition, lastHandledEventSequenceNumber, fromStartWhenNothingRead);
        }
        finally
        {
            Skips.Release(partition, ownership);
        }

        CompleteHeldBackDelivery(partition, lastHandledEventSequenceNumber);
        await EvaluateAndRepairMissedDeliveries();
    }

    async Task ProbeAndStartCatchupJob(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, bool fromStartWhenNothingRead)
    {
        if (!lastHandledEventSequenceNumber.IsActualValue && !fromStartWhenNothingRead)
        {
            logger.LastHandledEventIsNotActualValue();
            return;
        }

        // With no read position the partition has no known position beyond its start, so catch-up begins there.
        var fromSequenceNumber = lastHandledEventSequenceNumber.IsActualValue ? lastHandledEventSequenceNumber.Next() : EventSequenceNumber.First;
        await ProbeAndStartCatchupJobFrom(partition, fromSequenceNumber);
    }

    async Task ProbeAndStartCatchupJobFrom(Key partition, EventSequenceNumber fromSequenceNumber)
    {
        if (!fromSequenceNumber.IsActualValue) return;

        if (State.RunningState == ObserverRunningState.Replaying)
        {
            logger.SkippingPartitionCatchUpBecauseObserverIsReplaying();
            return;
        }
        if (failures.State.IsFailed(partition))
        {
            logger.PartitionToCatchUpIsFailing(partition);
            return;
        }
        Skips.ProbedFrom(partition, fromSequenceNumber);
        var heldBack = HeldBackRangeFrom(partition, fromSequenceNumber);
        var needCatchupResult = await NeedsCatchup(partition, fromSequenceNumber);
        var foundNothing = needCatchupResult.Match(needCatchup => !needCatchup, error => error == GetSequenceNumberError.NotFound);
        if (foundNothing) await ForgetUndeliverableHeldBackRange(partition, fromSequenceNumber, heldBack);
        await needCatchupResult.Match(
            needCatchup => needCatchup
                ? StartCatchupJob(partition, fromSequenceNumber)
                : Task.CompletedTask,
            error =>
            {
                switch (error)
                {
                    case GetSequenceNumberError.NotFound:
                        logger.LastHandledEventForPartitionUnavailable(partition, _observerKey);
                        return Task.CompletedTask;
                    default:
                        return PartitionFailed(partition, fromSequenceNumber, ["Event Sequence storage error caused partition to try recover"], string.Empty);
                }
            });
    }

    async Task StartCatchupJob(Key partition, EventSequenceNumber nextEventSequenceNumber) =>
        await TryStartCatchupJob(partition, nextEventSequenceNumber);

    async Task<PartitionCatchUpStart> TryStartCatchupJob(Key partition, EventSequenceNumber nextEventSequenceNumber, Action<ulong?>? onClaimed = null)
    {
        // A replay may have taken the partition while the catch-up probe was awaiting storage.
        if (State.ReplayingPartitions.Contains(partition)) return PartitionCatchUpStart.OwnedByReplay;
        if (IsRetired || _removed || _isFastForwarding) return PartitionCatchUpStart.Deferred;
        if (IsWithoutClient)
        {
            DeferringPartitionCatchUpWithoutClient(logger, partition);
            return PartitionCatchUpStart.Deferred;
        }

        ForgetPartitionProgress(partition);
        logger.StartingCatchUpForPartition(partition, nextEventSequenceNumber);
        Skips.JobStarted(partition);

        // The hold and claim are persisted before the job starts, so admission finds the claim the job is stamped with.
        using var start = BeginPartitionJobStart();
        var granting = GrantPartitionsBeforeStart([partition], ClaimHolderKind.PartitionCatchUp, nextEventSequenceNumber);

        // Both are already taken in memory while the write is awaited, and stay there if it fails.
        onClaimed?.Invoke(_shadowClaims.ClaimFor(partition)?.Epoch.Value);
        var epochs = await granting;
        var epoch = epochs[partition];
        if (PartitionJobStartAbandoned() || (onClaimed is not null && IsCheckingTerminalCatchUp && epoch is null)) return PartitionCatchUpStart.Deferred;
        RememberPartitionReadStart(partition, ReadStart(nextEventSequenceNumber, ReaderScope) with { CatchUpEpoch = epoch });
        var started = await _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            new(_observerKey, Definition.Type, partition, nextEventSequenceNumber, Definition.EventTypes) { ReaderScope = ReaderScope, OwnershipEpoch = epoch });
        return started is not null && started.TryGetResult(out var jobId) && jobId != JobId.NotSet ? PartitionCatchUpStart.Started : PartitionCatchUpStart.Failed;
    }

    bool PartitionJobStartAbandoned() => IsRetired || _removed || !_observerExists;

    /// <summary>
    /// Remembers a catch-up job that has reported its work as done, so no catch-up takes it as an owner.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> of the job that concluded.</param>
    /// <remarks>
    /// Forgotten by <see cref="ForgetFinishedConcludedCatchUpJobs"/> once the job store confirms it has finished.
    /// </remarks>
    void RememberConcludedCatchUpJob(JobId jobId)
    {
        if (jobId == JobId.NotSet) return;
        _concludedCatchUpJobs.Add(jobId);
    }

    void BeginCatchUpConclusion()
    {
        _catchUpConclusionsInFlight++;
        _catchUpConclusionsApplied ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    void EndCatchUpConclusion()
    {
        if (--_catchUpConclusionsInFlight == 0 && _catchUpConclusionsApplied is { } applied)
        {
            _catchUpConclusionsApplied = null;
            applied.SetResult();
        }
    }

    /// <summary>
    /// Waits until every concluded catch-up job reporting back has had its position applied.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A concluded job stops counting as an owner before its position is applied, as the handover awaits storage in
    /// between. A catch-up that looked up the jobs in that window found no owner and started a new job from the old
    /// position, delivering everything the concluded job had already handled a second time (#6145). Waiting after
    /// the lookup and before the job is started, then taking the position afresh, closes the window: the handover routes only after it, and a
    /// catch-up it routes into adopts the acquisition that is waiting.
    /// </remarks>
    async Task CatchUpConclusionsApplied()
    {
        while (_catchUpConclusionsApplied is { } applied)
        {
            await applied.Task;
        }
    }

    /// <summary>
    /// Forgets the remembered concluded catch-up jobs the job store confirms have finished or no longer exist.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A concluded job is only dangerous while it is unfinished - that is what makes it look like an owner. Once it has
    /// finished it can be forgotten, which is what keeps the remembered set bounded on an activation that is kept alive.
    /// Each job is confirmed on its own, because a listing cannot tell a finished job from a failed lookup: the jobs
    /// manager reports that failure as an empty listing, so an idle namespace never proved anything finished and every
    /// catch-up left its job behind. A failed lookup forgets nothing, since readmitting a concluded job that is still
    /// finalizing strands the observer on a job that will never report back again. A job concluding meanwhile is not
    /// in the snapshot and is judged next time.
    /// </remarks>
    async Task ForgetFinishedConcludedCatchUpJobs()
    {
        if (_concludedCatchUpJobs.Count == 0) return;
        var jobStorage = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;
        foreach (var jobId in _concludedCatchUpJobs.ToArray())
        {
            var job = await jobStorage.GetJob(jobId);
            var hasFinished =
                (job.TryGetError(out var error) && error == Cratis.Choreography.Storage.Jobs.JobError.NotFound) ||
                (job.TryGetResult(out var state) && state.Status.HasFinished());
            if (hasFinished)
            {
                _concludedCatchUpJobs.Remove(jobId);
            }
        }
    }

    /// <summary>
    /// Checks whether a partition has events from a position on that a catch-up job would deliver.
    /// </summary>
    /// <param name="partition">The partition to check.</param>
    /// <param name="fromSequenceNumber">The position to look from.</param>
    /// <returns>Whether there is anything to catch up, or the error from looking.</returns>
    /// <remarks>
    /// An observer of all events is subscribed without event types, which matches every stored event. Its jobs read the
    /// registered event types, and a redacted event has none of them. Looking for more than the jobs read would start a
    /// job that reads nothing, which looks again and starts the next one, without end.
    /// </remarks>
    async Task<Result<bool, GetSequenceNumberError>> NeedsCatchup(Key partition, EventSequenceNumber fromSequenceNumber) =>
        (await NextEventForPartitionCatchUp(partition, fromSequenceNumber))
            .Match<Result<bool, GetSequenceNumberError>>(number => number.IsActualValue, error => error);

    async Task<Result<EventSequenceNumber, GetSequenceNumberError>> NextEventForPartitionCatchUp(Key partition, EventSequenceNumber fromSequenceNumber)
    {
        var next = await NextEventFrom(partition, fromSequenceNumber, _subscription.EventTypes);
        if (!State.SubscribesToAllEvents || !next.TryGetResult(out var first) || !first.IsActualValue) return next;

        try
        {
            next = await NextEventFrom(partition, fromSequenceNumber, await GetEventTypes());
            if (next.TryGetError(out var error) && error != GetSequenceNumberError.NotFound) return error;
            if (next.TryGetResult(out var firstOfKnownType) && firstOfKnownType == first) return first;

            // The first event is redacted, or its type was registered on another silo a moment ago and the list held here is
            // older. The job reads with the same list and would pass over that event, even when an event of a known type comes
            // after it. Reloading affects the whole event store, so it is kept for this case.
            storage.GetEventStore(_observerKey.EventStore).EventTypes.Invalidate(EventTypeId.Unknown);
            return await NextEventFrom(partition, fromSequenceNumber, await GetEventTypes());
        }
        catch (Exception exception)
        {
            logger.CouldNotLookUpRegisteredEventsForPartitionCatchUp(exception, partition);
            return GetSequenceNumberError.StorageError;
        }
    }

    Task<Result<EventSequenceNumber, GetSequenceNumberError>> NextEventFrom(Key partition, EventSequenceNumber fromSequenceNumber, IEnumerable<EventType> eventTypes) =>
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(fromSequenceNumber, eventTypes, partition);
}
