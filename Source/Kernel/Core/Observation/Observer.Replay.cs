// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    const string ReplayCompletionReport = "a replay completion";
    const string ReplayRefusalReport = "a replay refusal";
    const string ReplayCancellationReport = "a replay cancellation";
    const string ReplayPreparationFailureReport = "a replay preparation failure";

    /// <summary>
    /// Activation-local pending partition replays. Partition replay requests and their release callbacks are non-interleaving grain calls.
    /// </summary>
    readonly Dictionary<Key, List<PendingPartitionReplay>> _pendingPartitionReplays = [];

    /// <summary>
    /// Queued replays that already have the hold but have not submitted a start to the jobs manager.
    /// </summary>
    readonly Dictionary<Key, QueuedPartitionReplayStart> _queuedPartitionReplayStarts = [];

    readonly Dictionary<Key, JobId> _partitionReplayJobs = [];
    int _partitionReplayStartsInFlight;
    int _partitionReplayStartVersion;

    /// <inheritdoc/>
    /// <remarks>
    /// A transition requested while another is in progress is only scheduled, and a later request replaces it. The only
    /// call that can be transitioning while this one runs is an interleaving <see cref="CaughtUp(JobId, EventSequenceNumber)"/>, whose routing then
    /// picks the next state itself and so silently replaced the replay. Waiting for those handovers to settle lets the
    /// replay transition run here, in this call, so the job id returned is the one this call started or resumed.
    /// </remarks>
    public async Task<JobId> Replay()
    {
        await using var admission = await AdmitRehearsalObserverStart();
        if (!await CanStartReplay())
        {
            return JobId.NotSet;
        }

        if (await IsHeldByFailedReplay())
        {
            // The observer owes a replay that no job owns. Routing starts it now instead of after the watchdog's delay.
            await TransitionTo<Routing>();
        }

        // Nothing from here until the transition has marked itself in progress may yield: CanTransitionTo completes
        // synchronously and the transition is marked in progress before its first await, so no handover can start
        // routing in between and replace it.
        if (State.RunningState != ObserverRunningState.Replaying)
        {
            ForgetPartitionProgress();
            Skips.Reset();
            var canReplay = await CanTransitionTo<Replay>();
            await TransitionTo<Replay>();
            if (State.RunningState != ObserverRunningState.Replaying)
            {
                await ThrowIfReplayStartWasRefused(canReplay);
                if (canReplay)
                {
                    logger.ReplayTransitionDidNotTakeEffect();
                }

                return JobId.NotSet;
            }
        }

        var states = await GetStates();
        return HasRequestedReplayWaiting ? JobId.NotSet : states.OfType<Replay>().First().LastStartedJobId;
    }

    /// <inheritdoc/>
    public Task ReplayPartition(Key partition) => ReplayPartitionTo(partition, EventSequenceNumber.Max, Definition.EventTypes, false);

    /// <inheritdoc/>
    public Task ReplayPartition(Key partition, EventTypeSet eventTypes) =>
        ReplayPartitionTo(partition, EventSequenceNumber.Max, eventTypes, true);

    /// <inheritdoc/>
    public Task ReplayPartitionTo(Key partition, EventSequenceNumber sequenceNumber) =>
        ReplayPartitionTo(partition, sequenceNumber, Definition.EventTypes, false);

    /// <inheritdoc/>
    public Task Replayed(EventSequenceNumber lastHandledEventSequenceNumber) => Replayed(lastHandledEventSequenceNumber, null);

    /// <inheritdoc/>
    public Task Replayed(EventSequenceNumber lastHandledEventSequenceNumber, ulong? ownershipEpoch) =>
        Replayed(lastHandledEventSequenceNumber, ownershipEpoch, JobId.NotSet);

    /// <inheritdoc/>
    public Task Replayed(EventSequenceNumber lastHandledEventSequenceNumber, ulong? ownershipEpoch, JobId jobId) =>
        ReplayedSuccessfullySince(lastHandledEventSequenceNumber, new Dictionary<Key, EventSequenceNumber>(), [], DateTimeOffset.MinValue, ownershipEpoch, jobId);

    /// <inheritdoc/>
    public Task ReplayedSuccessfullySince(EventSequenceNumber lastHandledEventSequenceNumber, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt) =>
        ReplayedSuccessfullySince(lastHandledEventSequenceNumber, replayedPartitions, replayedEventTypes, replayStartedAt, null);

    /// <inheritdoc/>
    public Task ReplayedSuccessfullySince(EventSequenceNumber lastHandledEventSequenceNumber, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt, ulong? ownershipEpoch) =>
        ReplayedSuccessfullySince(lastHandledEventSequenceNumber, replayedPartitions, replayedEventTypes, replayStartedAt, ownershipEpoch, JobId.NotSet);

    /// <inheritdoc/>
    public async Task ReplayedSuccessfullySince(EventSequenceNumber lastHandledEventSequenceNumber, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt, ulong? ownershipEpoch, JobId jobId)
    {
        if (IgnoresStaleRelease(ClaimHolderKind.ObserverReplay, null, ownershipEpoch)) return;
        var replayedWildcard = ReaderScope.IsWildcard && replayedPartitions.Count > 0 &&
            await GetReplayRequest(jobId) is ReplayObserverRequest { ReaderScope.IsWildcard: true };
        if (IgnoresStaleRelease(ClaimHolderKind.ObserverReplay, null, ownershipEpoch)) return;
        if (await IsFromAReplacedReplayJob(jobId, ReplayCompletionReport)) return;
        var hasCompleted = await HasCompletedReplayJob(jobId);
        if (HasRequestedReplayWaiting && IgnoresStaleRelease(ClaimHolderKind.ObserverReplay, null, ownershipEpoch)) return;
        if (IsReportFromBlockingReplay(ownershipEpoch, jobId)) return;
        if (hasCompleted)
        {
            IgnoredRepeatedReplayCompletion(logger, jobId);
            await RouteAfterRepeatedReport();
            return;
        }

        await CompleteReplay(lastHandledEventSequenceNumber, replayedPartitions, replayedEventTypes, replayStartedAt, replayedWildcard, jobId);
    }

    /// <inheritdoc/>
    public Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber) => CompletePartitionReplay(partition, lastHandledEventSequenceNumber, [], EventSequenceNumber.Unavailable);

    /// <inheritdoc/>
    public Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventType[] replayedEventTypes) =>
        CompletePartitionReplay(partition, lastHandledEventSequenceNumber, replayedEventTypes, EventSequenceNumber.Unavailable);

    /// <inheritdoc/>
    public Task PartitionReplayPartiallyCompleted(Key partition, EventSequenceNumber lastHandledEventSequenceNumber) => CompletePartitionReplay(partition, lastHandledEventSequenceNumber, [], EventSequenceNumber.Unavailable);

    /// <inheritdoc/>
    public Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, EventType[] replayedEventTypes) =>
        PartitionReplayed(partition, lastHandledEventSequenceNumber, lastScannedEventSequenceNumber, replayedEventTypes, null);

    /// <inheritdoc/>
    public Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, EventType[] replayedEventTypes, ulong? ownershipEpoch) =>
        PartitionReplayed(partition, lastHandledEventSequenceNumber, lastScannedEventSequenceNumber, replayedEventTypes, ownershipEpoch, JobId.NotSet);

    /// <inheritdoc/>
    public async Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, EventType[] replayedEventTypes, ulong? ownershipEpoch, JobId jobId)
    {
        // A failed write may already have replaced the predecessor's claim in memory. Its report still owes that write.
        if (_queuedPartitionReplayStarts.TryGetValue(partition, out var queued) && queued.PersistHandover &&
            queued.ReplayPredecessorEpoch == ownershipEpoch && await ResumeQueuedReplayHandover(partition, isReplayCompletionReport: true))
        {
            return;
        }

        if (IgnoresStaleRelease(ClaimHolderKind.PartitionReplay, partition, ownershipEpoch)) return;
        var replayedWildcard = ReaderScope.IsWildcard && replayedEventTypes.Length > 0 &&
            await GetReplayRequest(jobId) is ReplayObserverPartitionRequest { ReplaysAllEventTypes: true, ReaderScope.IsWildcard: true } request &&
            request.Key == partition && request.FromSequenceNumber == EventSequenceNumber.First;
        if (IgnoresStaleRelease(ClaimHolderKind.PartitionReplay, partition, ownershipEpoch)) return;
        if (await ResumeQueuedReplayHandover(partition, isReplayCompletionReport: true)) return;
        if (jobId != JobId.NotSet && _partitionReplayJobs.TryGetValue(partition, out var trackedJob) && jobId != trackedJob)
        {
            IgnoredPartitionReplayCompletion(logger, partition, jobId, trackedJob);
            return;
        }

        var continued = ContinuedReplayOf(partition);
        if (continued is not null)
        {
            var unread = await FindUnreadPartOfContinuedReplay(continued, jobId, lastHandledEventSequenceNumber);
            if (!IsCurrentContinuedReplay(continued)) return;
            if (unread is not null)
            {
                await HoldContinuedReplay(continued, unread);
                return;
            }
        }

        var start = jobId == JobId.NotSet ? null : TakePartitionReadStart(partition, _ => _.Replay == jobId);
        ForgetPartitionReplayRetryStarts(partition);
        var isTrackedReplay = _partitionReplayJobs.Remove(partition, out var startedJob) && jobId == startedJob;
        await CompletePartitionReplay(partition, lastHandledEventSequenceNumber, replayedEventTypes, lastScannedEventSequenceNumber, jobId, replayedWildcard, start, isTrackedReplay, ownershipEpoch);

        // The next partition that waits to be continued can start now.
        if (continued is not null) ScheduleOwnerlessReplayRepair([]);
    }

    /// <summary>
    /// Forgets a concluded replay before the next replay can start or resume.
    /// </summary>
    /// <param name="waiting">Whether an existing requested replay owns the start.</param>
    /// <returns>True if the job may start; false if the watchdog must retry.</returns>
    /// <exception cref="ObserverActivationSealed">The activation could not confirm that the conclusion was cleared.</exception>
    internal async Task<bool> TryPersistClearedReplayConclusion(bool waiting)
    {
        if (State.LastConcludedReplayJob is not { } concluded) return true;

        // A crash after the clear but before the start can repeat an old report, but cannot lose events.
        var writes = _persistedStateWrites;
        State = State with { LastConcludedReplayJob = null };
        try
        {
            await WriteStateAsync();
            if (!CanContinueStateWrite() || writes == _persistedStateWrites || State.LastConcludedReplayJob is not null)
            {
                throw new ObserverActivationSealed(_observerKey);
            }

            return true;
        }
        catch (Exception error)
        {
            if (State.LastConcludedReplayJob is null) State = State with { LastConcludedReplayJob = concluded };
            if (waiting || error is ObserverActivationSealed || !CanContinueStateWrite()) throw;

            ReplayStartFailed();
            CouldNotClearReplayConclusion(logger, error);
            return false;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Could not clear the concluded replay before starting another replay; it will be retried")]
    static partial void CouldNotClearReplayConclusion(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not flush handled-event counts while completing replay; counts remain pending")]
    static partial void FailedFlushingHandledCountsOnReplay(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Information, "Observer ignored {Report} from replay job {ReportingJob}; the replay is run by job {TrackedJob}")]
    static partial void IgnoredReportFromReplacedReplayJob(ILogger logger, string report, JobId reportingJob, JobId trackedJob);

    [LoggerMessage(LogLevel.Information, "Observer ignored a repeated completion from replay job {ReportingJob}; the replay it ran has already ended")]
    static partial void IgnoredRepeatedReplayCompletion(ILogger logger, JobId reportingJob);

    [LoggerMessage(LogLevel.Information, "Observer ignored a partition replay completion for {Partition} from job {ReportingJob}; the partition replay is run by job {TrackedJob}")]
    static partial void IgnoredPartitionReplayCompletion(ILogger logger, Key partition, JobId reportingJob, JobId trackedJob);

    /// <summary>
    /// Reports that a queued replay is still owed after its preparation failed.
    /// </summary>
    /// <param name="logger">The observer's logger.</param>
    /// <param name="level">Warning on the first failure and debug for later attempts.</param>
    /// <param name="exception">The failure during preparation.</param>
    /// <param name="partition">The held partition.</param>
    [LoggerMessage("Could not prepare the queued replay of partition {Partition}; the request and hold are kept for retry")]
    static partial void QueuedPartitionReplayPreparationFailed(ILogger logger, LogLevel level, Exception exception, Key partition);

    /// <summary>
    /// Reports that the queued replay was permanently refused.
    /// </summary>
    /// <param name="logger">The observer's logger.</param>
    /// <param name="exception">The reason the replay is unsupported.</param>
    /// <param name="partition">The held partition.</param>
    [LoggerMessage(LogLevel.Warning, "Refused the queued replay of partition {Partition} because its projection has a global sink")]
    static partial void QueuedPartitionReplayRefused(ILogger logger, Exception exception, Key partition);

    async Task<bool> IsFromAReplacedReplayJob(JobId jobId, string report)
    {
        if (jobId == JobId.NotSet) return false;

        var trackedJob = (await GetStates()).OfType<Replay>().First().LastStartedJobId;
        if (trackedJob == JobId.NotSet || jobId == trackedJob) return false;

        IgnoredReportFromReplacedReplayJob(logger, report, jobId, trackedJob);
        return true;
    }

    /// <summary>
    /// Checks whether a report from a job has already ended the replay it ran.
    /// </summary>
    /// <param name="jobId">The job that reports, when it is known.</param>
    /// <returns>True if it has, false if not.</returns>
    async Task<bool> HasCompletedReplayJob(JobId jobId) =>
        jobId != JobId.NotSet &&
        (State.LastConcludedReplayJob == jobId || (await GetStates()).OfType<Replay>().First().CompletedJobId == jobId);

    /// <summary>
    /// Routes the observer when the end of its replay is reported again, unless it already observes.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The report can come again because routing after the first one failed, at any point, so every other state is routed.
    /// Routing an observer that observes would take its working queue subscription down. It stores its state again, as that may be
    /// what failed, and looks for the events it knows it may have missed, with the subscription in place.
    /// </remarks>
    async Task RouteAfterRepeatedReport()
    {
        if (IsRetired || _removed || IsQuarantined) return;

        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        if (await GetCurrentState() is Observing { HasEntered: true } observing)
        {
            await WriteStateAsync();

            // Left while the state was written: whatever took over routes the observer itself.
            if (!observing.HasEntered) return;

            if (observing.MissedEventsCheckOwed)
            {
                // What cannot be checked now stays owed, and the watchdog repeats it.
                await CheckOwedMissedEvents();
                return;
            }

            if (!observing.RoutesAgain) return;
        }

        await TransitionTo<Routing>();
    }

    /// <summary>
    /// Guards a full replay request, refusing before progress is reset, replay is entered or a job is started.
    /// </summary>
    /// <returns>True when the observer can replay; false when it is retired, removed or not replayable.</returns>
    async Task<bool> CanStartReplay()
    {
        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();
        if (IsRetired || !Definition.IsReplayable)
        {
            return false;
        }

        // Refuse before resetting progress, entering replay, or starting a job. The handler also guards
        // persisted jobs that resume without coming through this observer entry point.
        await GlobalProjectionReplay.EnsureSupported(storage, _observerKey, Definition.Type);
        await GenerationInitializationReplay.EnsureReplayAdmitted(storage, _observerKey, Definition.Type);

        while (_catchUpHandoversSettled is { } settled)
        {
            logger.WaitingForCatchUpHandoverBeforeReplay();
            await settled.Task;
        }

        return !(IsRetired || _removed || !Definition.IsReplayable);
    }

    async Task<IObserverJobRequest?> GetReplayRequest(JobId jobId)
    {
        if (jobId == JobId.NotSet) return null;
        var jobs = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;
        var result = await jobs.GetJob(jobId);
        return result.TryGetResult(out var job) && job.Request is IObserverJobRequest request && request.ObserverKey == _observerKey
            ? request
            : null;
    }

    async Task<bool> ReplayReadFailedEvent(IEventSequenceStorage eventSequenceStorage, Key partition, EventSequenceNumber failedAt, HashSet<EventTypeId> eventTypeIds, bool replayedWildcard, bool checkFilters = false)
    {
        // A later event in this partition or in another partition does not prove the failed event was read.
        AppendedEvent failedEvent;
        try
        {
            failedEvent = await eventSequenceStorage.GetEventAt(failedAt);
        }
        catch (Exception exception)
        {
            logger.FailedLookingUpReplayFailure(exception, partition, failedAt);
            return false;
        }

        if (failedEvent is null || failedEvent.Context.SequenceNumber != failedAt ||
            failedEvent.Context.EventSourceId != partition.ToString() ||
            (!replayedWildcard && !eventTypeIds.Contains(failedEvent.Context.EventType.Id)))
        {
            return false;
        }

        return !checkFilters || ObserverEventPreparation.Prepare(
            EventObservationState.Replay, [failedEvent], eventTypeIds.Where(type => type != GlobalEventTypes.Redaction).ToHashSet(), _subscription.Filters).Length != 0;
    }

    async Task CompleteReplay(EventSequenceNumber lastHandledEventSequenceNumber, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt, bool replayedWildcard, JobId jobId)
    {
        if (IsRetired || _removed) return;

        // Read before anything changes: a replay whose unread events can not be found is not concluded.
        var (canConclude, unfinished) = await ReadUnfinishedReplay(jobId, lastHandledEventSequenceNumber, replayStartedAt);
        if (!canConclude || IsRetired || _removed || await IsFromAReplacedReplayJob(jobId, ReplayCompletionReport)) return;
        try
        {
            await FlushPendingHandledCounts();
        }
        catch (Exception exception)
        {
            FailedFlushingHandledCountsOnReplay(logger, exception);
        }

        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        Skips.Reset();

        var eventTypeIds = replayedEventTypes.Select(_ => _.Id).ToHashSet();
        if ((replayedWildcard || eventTypeIds.Count > 0) && replayedPartitions.Count > 0)
        {
            var eventSequenceStorage = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).GetEventSequence(_observerKey.EventSequenceId);
            var coversEveryEventType = ReaderScope.IsWildcard ? replayedWildcard : Definition.EventTypes.All(_ => eventTypeIds.Contains(_.Id));
            foreach (var failedPartition in Failures.Partitions.ToArray())
            {
                if (failedPartition.LastAttempt.SequenceNumber.IsUnavailable || HasLostItsCatchUp(failedPartition))
                {
                    Func<EventSequenceNumber, Task<bool>>? confirmsCoverage = RefusedRetryAttempt(failedPartition) is { } refused
                        ? replayWatermark => refused.SequenceNumber.IsActualValue && refused.SequenceNumber <= replayWatermark
                            ? ReplayReadFailedEvent(eventSequenceStorage, failedPartition.Partition, refused.SequenceNumber, eventTypeIds, replayedWildcard, checkFilters: true)
                            : Task.FromResult(false)
                        : null;
                    await ResolveFailureCoveredByFullReplay(failedPartition, replayedPartitions, coversEveryEventType, replayStartedAt, confirmsCoverage);
                    continue;
                }

                if (!replayedPartitions.TryGetValue(failedPartition.Partition, out var handledTo) ||
                    !handledTo.IsActualValue || failedPartition.LastAttempt.SequenceNumber > handledTo ||
                    failedPartition.LastAttempt.Occurred > replayStartedAt ||
                    !ReplayCanClearRetryStart(failedPartition, handledTo, eventTypeIds, replayedWildcard))
                {
                    continue;
                }

                if (await ReplayReadFailedEvent(eventSequenceStorage, failedPartition.Partition, failedPartition.LastAttempt.SequenceNumber, eventTypeIds, replayedWildcard))
                {
                    await ResolveFailedPartition(failedPartition.Partition);
                }
            }
        }

        if (unfinished is not null && !CanGrantClaims() && !await PersistUnclaimedReplayRetries(jobId, unfinished)) return;

        ResetWaitingReplayStartBackoff();
        var before = State;
        State = State with
        {
            IsReplaying = false,
            LastHandledEventSequenceNumber = lastHandledEventSequenceNumber,
            NextEventSequenceNumber = lastHandledEventSequenceNumber == EventSequenceNumber.Unavailable ? EventSequenceNumber.First : lastHandledEventSequenceNumber.Next()
        };
        State.CatchingUpPartitions.Clear();
        _ownerlessCatchUps.Clear();
        ResetRegisteredCatchUp();
        State.ReplayingPartitions.Clear();
        _pendingPartitionReplays.Clear();
        _queuedPartitionReplayStarts.Clear();
        _partitionReplayJobs.Clear();
        _countsRemovedForReplay.Clear();
        _ownerlessReplays.Clear();
        _unconfirmedReplayStarts.Clear();
        _reportedUnreadableDefinitions.Clear();
        _reportedReplayRepairFailures.Clear();
        _failuresCountedForReplays.Clear();
        ForgetFullReplayRetryStarts();
        _retryStartsCoveredByReplay.Clear();
        _continuedReplayStarts.Clear();
        _partitionHoldsVersion++;
        await StoreReplayConclusion(jobId, unfinished, before);

        // Not before the write: a report that was not stored must be applied when it comes again.
        (await GetStates()).OfType<Replay>().First().CompletedJobId = jobId;
        await ReplayInRehearsalsAndBranches();
        if (!IsQuarantined)
        {
            await TransitionTo<Routing>();
        }
    }

    /// <summary>
    /// Stores a replay's conclusion together with its job identity so another activation can recognise a repeated report.
    /// </summary>
    /// <param name="jobId">The replay job, when it is known.</param>
    /// <param name="unfinished">The replay job state when it left partitions unread.</param>
    /// <param name="before">The observer state before it began to conclude the replay.</param>
    /// <returns>Awaitable task.</returns>
    async Task StoreReplayConclusion(JobId jobId, JobStateWithLastHandledEvent? unfinished, ObserverState before)
    {
        // This write precedes routing. A crash in between must not leave a concluded replay recorded as running.
        State = State with
        {
            LastConcludedReplayJob = jobId == JobId.NotSet ? State.LastConcludedReplayJob : jobId,
            RunningState = State.RunningState == ObserverRunningState.Replaying ? ObserverRunningState.Initializing : State.RunningState
        };

        try
        {
            await (unfinished is null ? WriteStateAsync() : StoreUnfinishedReplay(jobId, unfinished, before));
        }
        catch
        {
            State = State with { LastConcludedReplayJob = before.LastConcludedReplayJob, RunningState = before.RunningState };
            throw;
        }
    }

    /// <summary>
    /// Ends a partition replay, whether or not it handled anything.
    /// </summary>
    /// <param name="partition">The partition that was replayed.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event the replay handled, or <see cref="EventSequenceNumber.Unavailable"/>.</param>
    /// <param name="replayedEventTypes">The explicit event types reported by a complete all-type replay. A wildcard replay can report none.</param>
    /// <param name="lastScannedEventSequenceNumber">The last event the replay read, handled or excluded by the observer's filters.</param>
    /// <param name="jobId">The job that ran the replay, when it is known.</param>
    /// <param name="replayedWildcard">Whether the completed job read with wildcard scope.</param>
    /// <param name="start">Where the job started reading, when this activation started it.</param>
    /// <param name="isTrackedReplay">Whether the job is the replay this activation started last for the partition.</param>
    /// <param name="ownershipEpoch">The epoch of the replay reporting completion, if known.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Live delivery holds back a partition while it is replaying, so the replay marker must come down however the
    /// replay ended - including a replay that read only events the observer's filters exclude and so handled nothing.
    /// Events held back while it replayed are handed to catch-up from the furthest event the replay read.
    /// If no read or held-back boundary is known (including legacy jobs), catch-up falls back to the partition's start.
    /// </remarks>
    async Task CompletePartitionReplay(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventType[] replayedEventTypes, EventSequenceNumber lastScannedEventSequenceNumber, JobId? jobId = null, bool replayedWildcard = false, PartitionReadStart? start = null, bool isTrackedReplay = false, ulong? ownershipEpoch = null)
    {
        if (IsRetired || _removed || await ResumeQueuedReplayHandover(partition, isReplayCompletionReport: true)) return;
        var subscription = _subscription;
        var run = _partitionProgressRun;
        var invalidations = _partitionProgressInvalidations;

        // An older server reports without a job id, so this replay's own job can still be tracked here. It is not a newer replay.
        var completedJob = _partitionReplayJobs.GetValueOrDefault(partition);
        _countsRemovedForReplay.Remove(partition);
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        var replayReach = FurthestOf(lastHandledEventSequenceNumber, lastScannedEventSequenceNumber);
        var heldBackFrom = replayReach.IsActualValue ? replayReach.Next() : EventSequenceNumber.First;
        ClaimEpoch? handedOver = null;
        Skips.Completing(partition, replayReach);
        RecordCatchUpSkipReach(partition, replayReach);
        logger.FinishedReplayForPartition(partition);
        ShadowHandOverPartition(partition, ClaimHolderKind.PartitionReplay);

        // Keep holding live delivery if a fresh rebuild must run before catch-up.
        var hasFollowUp = State.RunningState != ObserverRunningState.Replaying && _pendingPartitionReplays.ContainsKey(partition);
        if (!hasFollowUp)
        {
            State.ReplayingPartitions.Remove(partition);
            _partitionHoldsVersion++;
            HandOverToCatchUp();
        }

        if (Failures.TryGet(partition, out var failedWithoutPosition) &&
            (failedWithoutPosition.LastAttempt.SequenceNumber.IsUnavailable || HasLostItsCatchUp(failedWithoutPosition)))
        {
            var lastAttempt = failedWithoutPosition.LastAttempt;
            if (HasLostItsCatchUp(failedWithoutPosition) && Definition.Type is ObserverType.Projection or ObserverType.Reducer)
            {
                // Unless the replay replaced the read model, the failure is the only sign that it can be wrong.
                // Replaying one partition of a projection never does.
                if (Definition.Type == ObserverType.Projection ||
                    !await ReplayedEverythingSinceFailureWithoutPosition(partition, jobId, FailedBeforeReplay(failedWithoutPosition, isTrackedReplay), mustReplaceReadModel: true) ||
                    !await ResolveFailedPartition(partition, replayedFailure: (failedWithoutPosition, lastAttempt), whenCleared: HandOverToCatchUp))
                {
                    logger.PartitionNeedsReplayOfTheWholeObserver(partition);
                }
            }
            else if (!await ReplayedEverythingSinceFailureWithoutPosition(partition, jobId, lastAttempt.Occurred) ||
                !await ResolveFailedPartition(partition, replayedFailure: (failedWithoutPosition, lastAttempt), whenCleared: HandOverToCatchUp))
            {
                logger.PartitionNeedsAnotherFullReplay(partition);
            }
        }
        else if (replayedEventTypes.Length > 0 && lastHandledEventSequenceNumber.IsActualValue &&
            Failures.TryGet(partition, out var failure) && failure.LastAttempt.SequenceNumber <= lastHandledEventSequenceNumber &&
            ReplayCanClearRetryStart(failure, lastHandledEventSequenceNumber, replayedEventTypes.Select(type => type.Id).ToHashSet(), replayedWildcard))
        {
            var eventSequenceStorage = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).GetEventSequence(_observerKey.EventSequenceId);
            AppendedEvent? failedEvent = null;
            try
            {
                failedEvent = await eventSequenceStorage.GetEventAt(failure.LastAttempt.SequenceNumber);
            }
            catch (Exception exception)
            {
                logger.FailedLookingUpReplayFailure(exception, partition, failure.LastAttempt.SequenceNumber);
            }

            if (failedEvent is not null && failedEvent.Context.SequenceNumber == failure.LastAttempt.SequenceNumber &&
                failedEvent.Context.EventSourceId == partition.ToString() && (replayedWildcard || replayedEventTypes.Any(_ => _.Id == failedEvent.Context.EventType.Id)))
            {
                await ResolveFailedPartition(partition, whenCleared: HandOverToCatchUp);
            }
        }

        if (IsRetired || _removed) return;
        var sameRun = IsPartitionProgressRun(subscription, run) && invalidations == _partitionProgressInvalidations;
        var allTypesReplayed = ReaderScope.IsWildcard
            ? replayedWildcard
            : Definition.EventTypes.All(observed => replayedEventTypes.Any(replayed => replayed == observed));
        RecordPartitionResult(partition, lastHandledEventSequenceNumber, sameRun && allTypesReplayed ? start : null);

        // A hold that was there before this read may skip this partition's events, so only one taken during the read owns the follow-up.
        var heldBeforeReading = IsHeldByCatchUp(partition);
        if (sameRun) await AdvanceThroughPartitionResults(partition, lastHandledEventSequenceNumber);
        if (IsRetired || _removed) return;

        // Defer catch-up to the follow-up, but give it this partition's first undelivered position.
        // The shared cursor can be ahead of it; a selected-type replay cannot vouch for that gap.
        if (hasFollowUp && !HasNewerReplay() &&
            await StartPendingPartitionReplay(partition, heldBackFrom, (Persist: true, IsReplayCompletionReport: true), ReleaseSupersededCatchUp, ownershipEpoch))
        {
            return;
        }

        await WriteStateAsync();
        if (IsRetired || _removed || HasNewerReplay()) return;
        if (await StartPendingPartitionReplay(partition, heldBackFrom, (Persist: false, IsReplayCompletionReport: true), ReleaseSupersededCatchUp)) return;
        if (handedOver is not null && _shadowClaims.ClaimFor(partition)?.Epoch != handedOver)
        {
            // Newer work owns the partition. After a failure that is its retry, which waits for the hold to go.
            if (Failures.IsFailed(partition)) await ReleaseOwnerlessCatchUpHold(partition);
            return;
        }

        // Catch-up cannot drain a replay queue whose replay hold this completion kept in place.
        if (!heldBeforeReading && IsHeldByCatchUp(partition)) return;

        // Empty partial replays report the position before held-back delivery when known; otherwise preserve the legacy fallback.
        await StartCatchupJobIfNeeded(partition, replayReach, fromStartWhenNothingRead: true);
        EvaluateSuspectedSkips();

        bool HasNewerReplay() => _partitionReplayJobs.TryGetValue(partition, out var currentJob) && currentJob != completedJob;

        void ReleaseSupersededCatchUp() => DropHandedOverCatchUpHold(partition, handedOver);

        void HandOverToCatchUp()
        {
            if (!State.ReplayingPartitions.Contains(partition)) handedOver = HandOverReplayToCatchUp(partition, jobId ?? completedJob, heldBackFrom) ?? handedOver;
        }
    }

    async Task ReplayPartitionTo(Key partition, EventSequenceNumber sequenceNumber, IEnumerable<EventType> eventTypes, bool retainOtherCounts)
    {
        await using var admission = await AdmitRehearsalObserverStart();
        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();

        // Asked before looking at the state, so nothing changes between that look and the mark on the partition.
        var replaysEveryEventType = retainOtherCounts && await NeedsEveryEventType(sequenceNumber);
        if (IsRetired || !Definition.IsReplayable)
        {
            return;
        }

        if (replaysEveryEventType)
        {
            eventTypes = Definition.EventTypes;
            retainOtherCounts = false;
        }

        if (State.RunningState == ObserverRunningState.Replaying)
        {
            logger.SkippingPartitionReplayBecauseObserverIsReplaying();
            return;
        }

        await GlobalProjectionReplay.EnsureSupported(storage, _observerKey, Definition.Type);
        var request = new PendingPartitionReplay(sequenceNumber, eventTypes.ToArray(), retainOtherCounts);
        if (State.ReplayingPartitions.Contains(partition) || IsHeldByCatchUp(partition))
        {
            QueuePartitionReplay(partition, request);
            return;
        }

        await StartPartitionReplay(partition, request);
    }

    /// <summary>
    /// Checks whether a replay of some event types has to read all of them, because the read model is rebuilt from its first event.
    /// </summary>
    /// <param name="sequenceNumber">The last event to replay.</param>
    /// <returns>True if it has to, false if not.</returns>
    async Task<bool> NeedsEveryEventType(EventSequenceNumber sequenceNumber) =>
        Definition.Type == ObserverType.Reducer &&
        sequenceNumber == EventSequenceNumber.Max &&
        (await PartitionRebuildEligibility.For(_observerKey, storage, clusterReleases)).IsEligible;

    async Task StartPartitionReplay(Key partition, PendingPartitionReplay request, QueuedPartitionReplayStart? queued = null)
    {
        var (sequenceNumber, eventTypesToReplay, retainOtherCounts) = request;
        if (queued is not null) await GlobalProjectionReplay.EnsureSupported(storage, _observerKey, Definition.Type);
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        ForgetPartitionProgress(partition);
        logger.AttemptReplayPartition(partition, sequenceNumber);
        await MarkReplayStart(partition);

        if (queued?.CountsPrepared != true) await PreparePartitionReplayCounts(partition, request, queued);

        // Capture and mark in the same synchronous turn, before awaiting storage or job admission. Live delivery
        // may interleave those awaits: events below this cursor were already handled or belong to existing
        // failure/catch-up work; events from here on cannot reach this partition while its replay marker is set.
        // The marker, hold and claim are persisted before the job starts, so admission finds the claim the job is stamped with.
        var heldBackFrom = queued?.HeldBackFrom ?? State.NextEventSequenceNumber;
        Skips.JobStarted(partition);
        RecordedHandlingState();
        using var start = BeginPartitionJobStart(isReplay: true);
        _ownerlessReplays.Remove(partition);
        _unconfirmedReplayStarts.Remove(partition);
        var writes = _persistedStateWrites;
        var epochs = await GrantPartitionsBeforeStart([partition], ClaimHolderKind.PartitionReplay, ShadowResumePosition());
        if (queued is not null && !CanContinueQueuedReplayAfterWrite(partition, writes)) return;
        queued?.OnHoldGranted?.Invoke();
        ForgetPartitionReplayRetryStarts(partition);

        // An earlier replay may have ended without reporting. Its id must not make this replay's completion look replaced
        // when the answer to this start is lost.
        _partitionReplayJobs.Remove(partition);
        var coveredStarts = !retainOtherCounts && Failures.TryGet(partition, out var failure)
            ? new Dictionary<Key, Guid?> { [partition] = failure.RetryStart?.Token }
            : null;
        var readStart = !retainOtherCounts ? ReadStart(EventSequenceNumber.First, ReaderScope) : null;
        var jobRequest = new ReplayObserverPartitionRequest(_observerKey, Definition.Type, partition, EventSequenceNumber.First, sequenceNumber, eventTypesToReplay)
        {
            ReplaysAllEventTypes = !retainOtherCounts,
            ReaderScope = ReaderScope,
            HeldBackFrom = heldBackFrom,
            OwnershipEpoch = epochs[partition]
        };

        // Once the start is sent, an exception does not prove it failed. Only the existing job reconciliation may settle it.
        if (queued is not null) DequeuePartitionReplay(partition);
        Result<JobId, StartJobError>? result;
        try
        {
            result = await _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(jobRequest);
        }
        catch
        {
            // Without an answer, the job may still be stored later. Keep checking until it is found.
            await SettleReplayWithLostStartAnswer(partition, epochs[partition]);
            throw;
        }

        if (result?.TryGetResult(out var jobId) is true)
        {
            _partitionReplayJobs[partition] = jobId;
            if (readStart is not null && IsCurrentReadStart(readStart) && State.ReplayingPartitions.Contains(partition))
            {
                RememberPartitionReadStart(partition, readStart with { Replay = jobId });
            }
            if (coveredStarts is not null) _retryStartsCoveredByReplay[jobId] = coveredStarts;
        }

        await SettleReplayThatDidNotStart(partition, heldBackFrom, epochs[partition], result);
    }

    /// <summary>
    /// Resets the counts replaced by the replay. A queued start remembers the subtraction across failed writes.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="request">The replay that will replace the counts.</param>
    /// <param name="queued">The preparation to resume, if this replay was queued.</param>
    /// <returns>Awaitable task.</returns>
    async Task PreparePartitionReplayCounts(Key partition, PendingPartitionReplay request, QueuedPartitionReplayStart? queued)
    {
        var eventTypeIdsToReplay = request.EventTypes.Select(_ => _.Id).ToHashSet();
        var handledCountsStorage = GetObserverHandledCountsStorage();
        var reset = queued?.Counts;
        if (reset is null)
        {
            var partitionCounts = await handledCountsStorage.GetFor(_observerId, partition);
            var replayed = request.RetainOtherCounts
                ? partitionCounts.Where(_ => eventTypeIdsToReplay.Contains(_.Key)).ToDictionary()
                : partitionCounts.ToDictionary();
            var retained = request.RetainOtherCounts
                ? partitionCounts.Where(_ => !eventTypeIdsToReplay.Contains(_.Key)).ToDictionary()
                : new Dictionary<EventTypeId, EventCount>();
            State = WithSubtractedPartitionHandledEventCounts(State, replayed);
            RecordedHandlingState();
            reset = new(replayed, retained);
            queued?.Counts = reset;
        }

        // Repeat the remove before replacing the retained counts: a failed increment may have been stored.
        await handledCountsStorage.RemoveFor(_observerId, partition);
        if (queued is null) TakeCounts(reset.Replayed);
        if (reset.Retained.Count > 0)
        {
            await handledCountsStorage.Increment(_observerId, partition, reset.Retained);
        }

        if (queued is not null)
        {
            TakeCounts(reset.Replayed);
            queued.CountsPrepared = true;
        }

        void TakeCounts(Dictionary<EventTypeId, EventCount> replayed)
        {
            TakePendingCountsForReplay(partition, request.RetainOtherCounts ? eventTypeIdsToReplay : null, replayed);
            _countsRemovedForReplay[partition] = replayed;
        }
    }

    void QueuePartitionReplay(Key partition, PendingPartitionReplay request)
    {
        if (!_pendingPartitionReplays.TryGetValue(partition, out var pending))
        {
            pending = [];
            _pendingPartitionReplays.Add(partition, pending);
        }

        // Coalesce equivalent work; a bounded or selected-type replay must not absorb a full repair.
        if (!pending.Exists(_ => _.Through == request.Through && _.RetainOtherCounts == request.RetainOtherCounts && _.EventTypes.SequenceEqual(request.EventTypes)))
        {
            pending.Add(request);
        }
    }

    void ReleaseCatchUpHold(Key partition)
    {
        _ownerlessCatchUps.Remove(partition);
        if (!State.CatchingUpPartitions.Remove(partition)) return;
        _partitionHoldsVersion++;
        QueueRecoveriesReleasedByCatchUp();
    }

    async Task DrainCatchUpPartitionReplays()
    {
        foreach (var partition in _pendingPartitionReplays.Keys.ToArray())
        {
            await DrainCatchUpPartitionReplay(partition);
        }
    }

    Task<bool> DrainCatchUpPartitionReplay(Key partition) =>
        DrainCatchUpPartitionReplay(partition, _heldBackDeliveries.TryGetValue(partition, out var heldBack) ? heldBack.First : State.NextEventSequenceNumber);

    async Task<bool> DrainCatchUpPartitionReplay(Key partition, EventSequenceNumber heldBackFrom)
    {
        if (IsHeldByCatchUp(partition) || IsQuarantined || State.RunningState == ObserverRunningState.Replaying ||
            State.ReplayingPartitions.Contains(partition) || !_pendingPartitionReplays.ContainsKey(partition))
        {
            return false;
        }

        return await StartPendingPartitionReplay(partition, heldBackFrom, (Persist: true, IsReplayCompletionReport: false));
    }

    /// <summary>
    /// Transfers the partition hold to the first queued replay, even if preparing its job needs another watchdog turn.
    /// </summary>
    /// <param name="partition">The partition to replay next.</param>
    /// <param name="heldBackFrom">The first position its predecessor did not deliver.</param>
    /// <param name="handover">Whether a handover write is owed and whether the caller is a replay job reporting completion.</param>
    /// <param name="onHoldGranted">Releases a superseded catch-up hold after the replay hold is stored.</param>
    /// <param name="replayPredecessorEpoch">The completed replay's epoch, before the attempted handover write changed the claim in memory.</param>
    /// <returns>Whether a queued replay took over the hold.</returns>
    async Task<bool> StartPendingPartitionReplay(Key partition, EventSequenceNumber heldBackFrom, (bool Persist, bool IsReplayCompletionReport) handover = default, Action? onHoldGranted = null, ulong? replayPredecessorEpoch = null)
    {
        if (State.RunningState == ObserverRunningState.Replaying || !_pendingPartitionReplays.TryGetValue(partition, out var pending)) return false;
        if (await ResumeQueuedReplayHandover(partition, handover.IsReplayCompletionReport)) return true;

        // Claim the handover before any await in preparation can let live delivery or routing through.
        State.ReplayingPartitions.Add(partition);
        _partitionHoldsVersion++;
        var start = new QueuedPartitionReplayStart(pending[0], heldBackFrom, handover.Persist, onHoldGranted) { ReplayPredecessorEpoch = replayPredecessorEpoch };
        _queuedPartitionReplayStarts.Add(partition, start);
        await TryStartQueuedPartitionReplay(partition, start, handover.IsReplayCompletionReport);
        return true;
    }

    /// <summary>
    /// Retries only the queued replays whose predecessors have already handed over, never a replay awaiting a start answer.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task RetryQueuedPartitionReplayStarts()
    {
        if (IsObserverReplaying() || !CanContinueStateWrite()) return;
        foreach (var (partition, start) in _queuedPartitionReplayStarts.ToArray())
        {
            if (!IsCurrentQueuedReplayStart(partition, start)) continue;
            try
            {
                await TryStartQueuedPartitionReplay(partition, start, isReplayCompletionReport: false);
            }
            catch (Exception exception) when (start.PersistHandover && IsCurrentQueuedReplayStart(partition, start))
            {
                ReportQueuedReplayStartFailure(partition, start, exception);
            }
        }
    }

    /// <summary>
    /// Resumes an outstanding handover without reapplying its predecessor's results.
    /// </summary>
    /// <param name="partition">The completed partition.</param>
    /// <param name="isReplayCompletionReport">Whether a replay job is reporting completion again.</param>
    /// <returns>Whether the completion was already applied in memory.</returns>
    async Task<bool> ResumeQueuedReplayHandover(Key partition, bool isReplayCompletionReport)
    {
        if (!_queuedPartitionReplayStarts.TryGetValue(partition, out var start) || !HoldsReplay(partition, null)) return false;
        if (start.PersistHandover) await TryStartQueuedPartitionReplay(partition, start, isReplayCompletionReport);
        return true;
    }

    /// <summary>
    /// Prepares a queued start without taking it out of the queue until the job request is ready to submit.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="start">The request and the preparation already confirmed for this handover.</param>
    /// <param name="isReplayCompletionReport">Whether an unconfirmed write must fail the replay job's completion report.</param>
    /// <returns>Awaitable task.</returns>
    async Task TryStartQueuedPartitionReplay(Key partition, QueuedPartitionReplayStart start, bool isReplayCompletionReport)
    {
        if (start.AttemptInFlight || !HasQueuedPartitionReplayStart(partition)) return;
        start.AttemptInFlight = true;
        try
        {
            if (start.PersistHandover)
            {
                var writes = _persistedStateWrites;
                await WriteStateAsync();
                if (!CanContinueQueuedReplayAfterWrite(partition, writes, isReplayCompletionReport)) return;
                start.PersistHandover = false;
            }

            if (CanContinueStateWrite()) await StartPartitionReplay(partition, start.Request, start);
        }
        catch (GlobalProjectionReplayNotSupported exception) when (!start.PersistHandover && IsCurrentQueuedReplayStart(partition, start))
        {
            await RefuseQueuedPartitionReplay(partition, start, exception);
        }
        catch (Exception exception) when (!start.PersistHandover && IsCurrentQueuedReplayStart(partition, start))
        {
            ReportQueuedReplayStartFailure(partition, start, exception);
        }
        finally
        {
            start.AttemptInFlight = false;
        }
    }

    /// <summary>
    /// Discards a replay whose projection now has a global sink, retaining the handover position for the next request or catch-up.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="start">The refused replay.</param>
    /// <param name="exception">The permanent replay refusal.</param>
    /// <returns>Awaitable task.</returns>
    async Task RefuseQueuedPartitionReplay(Key partition, QueuedPartitionReplayStart start, GlobalProjectionReplayNotSupported exception)
    {
        QueuedPartitionReplayRefused(logger, exception, partition);
        DequeuePartitionReplay(partition);
        if (_pendingPartitionReplays.TryGetValue(partition, out var pending))
        {
            _queuedPartitionReplayStarts.Add(partition, new(pending[0], start.HeldBackFrom, false, start.OnHoldGranted));
            return;
        }

        var from = start.HeldBackFrom.IsActualValue ? start.HeldBackFrom : EventSequenceNumber.First;
        await ReleasePartitionReplay(partition, from, null);
    }

    /// <summary>
    /// Tests whether a preparation error still belongs to the queue, not a submitted job.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="start">The attempt that failed.</param>
    /// <returns>Whether this is still the current queued start.</returns>
    bool IsCurrentQueuedReplayStart(Key partition, QueuedPartitionReplayStart start) =>
        ReferenceEquals(_queuedPartitionReplayStarts.GetValueOrDefault(partition), start);

    /// <summary>
    /// Reports the first retryable failure as a warning and subsequent failures at debug level.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="start">The queued start that failed.</param>
    /// <param name="exception">The reason for the failure.</param>
    void ReportQueuedReplayStartFailure(Key partition, QueuedPartitionReplayStart start, Exception exception)
    {
        QueuedPartitionReplayPreparationFailed(logger, start.FailureReported ? LogLevel.Debug : LogLevel.Warning, exception, partition);
        start.FailureReported = true;
    }

    /// <summary>
    /// Tells routing and ownerless repair that the partition already has a queued replay taking over its hold.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <returns>Whether a queued start owns the hold.</returns>
    bool HasQueuedPartitionReplayStart(Key partition) => _queuedPartitionReplayStarts.ContainsKey(partition) && HoldsReplay(partition, null);

    /// <summary>
    /// Checks that a handover write reached storage and the queued replay still owns the hold.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="writes">The number of confirmed writes before this write.</param>
    /// <param name="isReplayCompletionReport">Whether the caller must not acknowledge completion without a confirmed handover.</param>
    /// <returns>Whether preparation can proceed.</returns>
    /// <exception cref="ObserverActivationSealed">A replay job reported completion, but its handover was not confirmed in storage.</exception>
    bool CanContinueQueuedReplayAfterWrite(Key partition, ulong writes, bool isReplayCompletionReport = false)
    {
        var confirmed = writes != _persistedStateWrites && CanContinueStateWrite() && HasQueuedPartitionReplayStart(partition);
        if (!confirmed && isReplayCompletionReport) throw new ObserverActivationSealed(_observerKey);
        return confirmed;
    }

    /// <summary>
    /// Hands the queued start off to the jobs manager; it must not be retried as a preparation failure from this point on.
    /// </summary>
    /// <param name="partition">The partition about to submit its first queued replay.</param>
    void DequeuePartitionReplay(Key partition)
    {
        _queuedPartitionReplayStarts.Remove(partition);
        var pending = _pendingPartitionReplays[partition];
        pending.RemoveAt(0);
        if (pending.Count == 0) _pendingPartitionReplays.Remove(partition);
    }

    /// <summary>
    /// Reports the job-boundary refusal only after the transition and its release have finished.
    /// </summary>
    /// <param name="enteredReplay">Whether this request entered replay.</param>
    /// <returns>Awaitable task.</returns>
    async Task ThrowIfReplayStartWasRefused(bool enteredReplay)
    {
        if (enteredReplay && (await GetStates()).OfType<Replay>().First().StartRefusal is { } refusal)
        {
            ExceptionDispatchInfo.Throw(refusal);
        }
    }

    async Task<bool> TransitionToReplayIfNeeded(int recovery)
    {
        if (IsRecoverySuperseded(recovery))
        {
            return true;
        }

        if (State.RunningState == ObserverRunningState.Replaying)
        {
            logger.Replaying();
            await TransitionTo<Replay>();
            return true;
        }

        var tailSequenceNumber = await _eventSequence.GetTailSequenceNumber();
        if (IsRecoverySuperseded(recovery))
        {
            return true;
        }

        var getNextToHandleResult = await _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(State.NextEventSequenceNumber, _subscription.EventTypes.ToList());
        if (IsRecoverySuperseded(recovery))
        {
            return true;
        }
        var firstAddedEventSequenceNumber = await GetFirstEventSequenceNumberForAddedEventTypes();
        if (IsRecoverySuperseded(recovery))
        {
            return true;
        }

        var nextUnhandledEventSequenceNumber = getNextToHandleResult.Match(eventSequenceNumber => eventSequenceNumber, _ => EventSequenceNumber.Unavailable);
        var replayEvaluator = new ReplayEvaluator(GrainFactory, _subscription.ObserverKey.EventStore, _observerKey.Namespace);
        var needsReplay = await replayEvaluator.Evaluate(new(
            State.Identifier,
            _subscription.ObserverKey,
            Definition,
            State,
            _subscription,
            tailSequenceNumber,
            nextUnhandledEventSequenceNumber,
            firstAddedEventSequenceNumber));
        if (IsRecoverySuperseded(recovery))
        {
            return true;
        }

        if (!needsReplay)
        {
            return false;
        }

        logger.NeedsToReplay();
        await TransitionTo<Replay>();
        return true;
    }

    async Task<EventSequenceNumber?> GetFirstEventSequenceNumberForAddedEventTypes()
    {
        var previousEventTypes = Definition.EventTypes.ToHashSet();
        var subscribedEventTypes = _subscription.EventTypes.ToHashSet();
        if (!previousEventTypes.IsProperSubsetOf(subscribedEventTypes))
        {
            return null;
        }

        var addedEventTypes = subscribedEventTypes.Except(previousEventTypes).ToList();
        var first = await _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(EventSequenceNumber.First, addedEventTypes);
        return first.Match(sequenceNumber => sequenceNumber, _ => EventSequenceNumber.Unavailable);
    }

    sealed record PendingPartitionReplay(EventSequenceNumber Through, EventType[] EventTypes, bool RetainOtherCounts);

    /// <summary>
    /// The queue head's handover position and preparation progress, kept until it reaches the jobs manager.
    /// </summary>
    /// <param name="Request">The replay asked for.</param>
    /// <param name="HeldBackFrom">The first event its predecessor did not deliver.</param>
    /// <param name="PersistHandover">Whether the predecessor's completion still needs to be stored.</param>
    /// <param name="OnHoldGranted">The action that releases a superseded catch-up hold.</param>
    sealed record QueuedPartitionReplayStart(PendingPartitionReplay Request, EventSequenceNumber HeldBackFrom, bool PersistHandover, Action? OnHoldGranted)
    {
        /// <summary>
        /// Gets or sets whether the handover write is still owed.
        /// </summary>
        public bool PersistHandover { get; set; } = PersistHandover;

        /// <summary>
        /// Gets the completed replay's claim epoch, if it reported one.
        /// </summary>
        public ulong? ReplayPredecessorEpoch { get; init; }

        /// <summary>
        /// Gets or sets the count reset once its snapshot has been read and subtracted from the totals.
        /// </summary>
        public PartitionReplayCountReset? Counts { get; set; }

        /// <summary>
        /// Gets or sets whether the count reset is finished and should not run again if granting the hold fails.
        /// </summary>
        public bool CountsPrepared { get; set; }

        /// <summary>
        /// Gets or sets whether a preparation failure was already reported for this request.
        /// </summary>
        public bool FailureReported { get; set; }

        /// <summary>
        /// Gets or sets whether another turn is already preparing this request.
        /// </summary>
        public bool AttemptInFlight { get; set; }
    }

    /// <summary>
    /// The stored counts before a queued replay started changing them.
    /// </summary>
    /// <param name="Replayed">Counts to replace, also including pending counts after preparation.</param>
    /// <param name="Retained">Counts the replay must not replace.</param>
    sealed record PartitionReplayCountReset(Dictionary<EventTypeId, EventCount> Replayed, Dictionary<EventTypeId, EventCount> Retained);
}
