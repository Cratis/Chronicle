// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Settles a partition that is held for a replay no job owns any more.
/// </content>
public partial class Observer
{
    static readonly TimeSpan _ownerlessReplayTimeout = TimeSpan.FromSeconds(20);
    static readonly string[] _replayDidNotReport = ["The replay of this partition did not report back"];
    readonly Dictionary<Key, ulong> _ownerlessReplays = [];
    readonly Dictionary<Key, ReplayHold> _unconfirmedReplayStarts = [];
    readonly HashSet<Key> _reportedUnreadableDefinitions = [];
    readonly HashSet<Key> _reportedReplayRepairFailures = [];
    readonly Dictionary<Key, ulong> _failuresCountedForReplays = [];
    IGrainTimer? _ownerlessReplayTimer;

    void ScheduleOwnerlessReplayRepair(Key[] partitions)
    {
        foreach (var partition in partitions)
        {
            var scope = new ObserverJobScope(ClaimHolderKind.PartitionReplay, partition);
            if (scope.EpochIn(State) is { } epoch) _ownerlessReplays[partition] = epoch.Value;
        }

        // Routing may be part of activation; the repair can start a job that asks this observer if it is subscribed.
        _ownerlessReplayTimer?.Dispose();
        _ownerlessReplayTimer = this.RegisterGrainTimer(
            RepairOwnerlessReplays,
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan });
    }

    async Task RepairOwnerlessReplays(CancellationToken cancellationToken)
    {
        foreach (var (partition, epoch) in _ownerlessReplays.ToArray())
        {
            if (!_ownerlessReplays.TryGetValue(partition, out var queuedEpoch) || queuedEpoch != epoch) continue;
            _ownerlessReplays.Remove(partition);
            if (!HasUnconfirmedReplayStart(partition)) await RepairOwnerlessReplay(partition, new(epoch));
        }
    }

    bool HasUnconfirmedReplayStart(Key partition) =>
        _unconfirmedReplayStarts.TryGetValue(partition, out var start) && HoldsReplay(partition, start.Epoch);

    Task SettleReplayWithLostStartAnswer(Key partition, ulong? epoch)
    {
        var start = new ReplayHold(epoch) { WaitingSince = _clock.GetTimestamp() };
        _unconfirmedReplayStarts[partition] = start;
        return RecheckUnconfirmedReplayStart(partition, start);
    }

    async Task RecheckUnconfirmedReplayStarts()
    {
        foreach (var (partition, start) in _unconfirmedReplayStarts.ToArray())
        {
            await RecheckUnconfirmedReplayStart(partition, start);
        }
    }

    Task RecheckUnconfirmedReplayStart(Key partition, ReplayHold start)
    {
        if (!ReferenceEquals(_unconfirmedReplayStarts.GetValueOrDefault(partition), start)) return Task.CompletedTask;
        if (HoldsReplay(partition, start.Epoch)) return RepairOwnerlessReplay(partition, start);

        _unconfirmedReplayStarts.Remove(partition);
        return Task.CompletedTask;
    }

    bool HoldsReplay(Key partition, ulong? epoch) =>
        !IsRetired && !_removed && KeyOwnsDefinition && State.ReplayingPartitions.Contains(partition) &&
        (epoch is null || new ObserverJobScope(ClaimHolderKind.PartitionReplay, partition).EpochIn(State)?.Value == epoch);

    async Task SettleReplayThatDidNotStart(Key partition, EventSequenceNumber heldBackFrom, ulong? epoch, Result<JobId, StartJobError>? result)
    {
        if (result is null || !result.TryGetError(out var error)) return;

        // A start that was not admitted stored no job; only the caller knows that.
        if (error == StartJobError.NotAdmitted)
        {
            logger.OwnerlessReplayDidNotRun(partition);
            await ReleaseRefusedPartitionReplay(partition, heldBackFrom, epoch);
            return;
        }

        // Without the epoch no stored job can be told apart from another replay's.
        if (epoch is not { } startedWith)
        {
            logger.KeepingOwnerlessReplayHold(LogLevel.Warning, partition, "StartedWithoutEpoch");
            return;
        }

        // Some steps may have started; only then can a missing job have done part of the replay.
        await RepairOwnerlessReplay(partition, new(startedWith, error == StartJobError.FailedStartingSomeJobSteps ? null : heldBackFrom));
    }

    /// <summary>
    /// Settles the hold of a partition whose replay job is not outstanding.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="hold">The epoch and, for a start whose absence permits release, the captured held-back position.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Without a stored job a hold found later may stand for a replay that ran partway. When a start returned a
    /// failure, a successful lookup distinguishes absence from an unreadable job store. A lost answer instead needs
    /// positive evidence of a stored job.
    /// </remarks>
    async Task RepairOwnerlessReplay(Key partition, ReplayHold hold)
    {
        if (!HoldsReplay(partition, hold.Epoch)) return;
        var unconfirmed = _unconfirmedReplayStarts.GetValueOrDefault(partition);
        if (unconfirmed is not null && !ReferenceEquals(unconfirmed, hold)) return;

        try
        {
            var jobs = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;
            var stored = await jobs.GetJobs(new JobQuery { Take = 0 });
            if (!stored.TryGetResult(out var all))
            {
                logger.KeepingReplayHoldWithoutJobListing(ReplayRepairFailureLevel(partition), partition);
                RepairOwnerlessReplayLater(partition, hold.Epoch);
                return;
            }

            if (!HoldsReplay(partition, hold.Epoch) || !ReferenceEquals(unconfirmed, _unconfirmedReplayStarts.GetValueOrDefault(partition))) return;

            var settled = await SettleReplayFromJobListing(jobs, partition, hold, all, unconfirmed is not null);

            // Keep the completed wait if settlement still needs to retry. A follow-up replay may have replaced the entry.
            if (settled && (!hold.TookClaimAway || !HoldsReplay(partition, hold.Epoch)) &&
                ReferenceEquals(hold, _unconfirmedReplayStarts.GetValueOrDefault(partition)))
            {
                _unconfirmedReplayStarts.Remove(partition);
            }

            // A repair that is queued again has not settled anything; its next failure is no news.
            if (!_ownerlessReplays.ContainsKey(partition)) _reportedReplayRepairFailures.Remove(partition);
        }
#pragma warning disable CA1031 // Whatever can not be read now leaves the partition held.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            logger.OwnerlessReplayRepairFailed(ReplayRepairFailureLevel(partition), exception, partition);
            RepairOwnerlessReplayLater(partition, hold.Epoch);
        }
    }

    /// <summary>
    /// Gets the level to report a failed repair at. The watchdog tries again on every tick; only the first failure is a warning.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <returns>The <see cref="LogLevel"/>.</returns>
    LogLevel ReplayRepairFailureLevel(Key partition) => _reportedReplayRepairFailures.Add(partition) ? LogLevel.Warning : LogLevel.Debug;

    void RepairOwnerlessReplayLater(Key partition, ulong? epoch)
    {
        if (epoch is { } stamped && HoldsReplay(partition, stamped)) _ownerlessReplays[partition] = stamped;
    }

    /// <summary>
    /// Keeps the hold for a reason that can pass by itself, and has the watchdog look again.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="epoch">The epoch of the hold.</param>
    /// <param name="reason">Why the hold can not be settled now.</param>
    void KeepOwnerlessReplayHoldForNow(Key partition, ulong? epoch, string reason)
    {
        logger.KeepingOwnerlessReplayHold(ReplayRepairFailureLevel(partition), partition, reason);
        RepairOwnerlessReplayLater(partition, epoch);
    }

    async Task<bool> SettleReplayFromJobListing(IJobStorage jobs, Key partition, ReplayHold hold, IEnumerable<JobState> all, bool lostStartAnswer)
    {
        var matching = all.Where(_ => IsReplayOf(_, partition, hold.Epoch));
        var job = matching.FirstOrDefault();

        // An unstamped job cannot be distinguished from historical owners, so keep the same ownership check as routing.
        var needsExactOwner = hold.Epoch is not null && lostStartAnswer;
        var potentialOwners = needsExactOwner ? matching : all;
        var hasOwner = potentialOwners.PartitionsHeldBy<ReplayObserverPartitionRequest>(_observerKey, DateTimeOffset.UtcNow, State).Contains(partition);

        // Without an epoch, a finished job may be an older replay's and says nothing about the start that was lost.
        if (lostStartAnswer && (job is null || (hold.Epoch is null && !hasOwner)))
        {
            if (HasWaitedLongEnoughForStart(partition, hold))
            {
                if (!hold.TookClaimAway)
                {
                    await TakeClaimFromLateStart(partition, hold);
                    return false;
                }

                await RepairReplayWithoutOutstandingOwner(jobs, partition, job, hold);
                return true;
            }

            if (!hold.TookClaimAway)
            {
                // The watchdog looks again for as long as the partition is held; only the first look is a warning.
                logger.ReplayStartAnswerLost(hold.Reported ? LogLevel.Debug : LogLevel.Warning, _observerKey, partition, hold.Epoch);
                hold.Reported = true;
            }

            return false;
        }

        if (!hasOwner) await RepairReplayWithoutOutstandingOwner(jobs, partition, job, hold);
        return true;
    }

    bool IsReplayOf(JobState job, Key partition, ulong? epoch) => job.Request is ReplayObserverPartitionRequest request &&
        request.ObserverKey == _observerKey && request.Key == partition && request.OwnershipEpoch == epoch;

    async Task RepairReplayWithoutOutstandingOwner(IJobStorage jobs, Key partition, JobState? job, ReplayHold hold)
    {
        if (job is null && hold.HeldBackFrom is { } heldBackFrom)
        {
            logger.OwnerlessReplayDidNotRun(partition);
            await ReleaseRefusedPartitionReplay(partition, heldBackFrom, hold.Epoch);
        }
        else if (job is null)
        {
            await RepairUnfinishedReplay(partition, hold, null, EventSequenceNumber.First);
        }
        else if (hold.Epoch is { } stamped)
        {
            // Only a stamped job can be identified as the job that owned this hold.
            await RepairReplayOfStoredJob(jobs, partition, job, stamped);
        }
    }

    async Task RepairReplayOfStoredJob(IJobStorage jobs, Key partition, JobState job, ulong epoch)
    {
        var request = (ReplayObserverPartitionRequest)job.Request;

        // Decided from the status history: successful steps are removed, so a missing step never proves that nothing ran.
        if (!job.WasEverPrepared())
        {
            logger.OwnerlessReplayDidNotRun(partition);
            await ReleaseRefusedPartitionReplay(partition, request.HeldBackFrom, epoch);
            return;
        }

        var replayEpoch = new ReplayEpoch(job.Id.Value);
        if (Failures.TryGet(partition, out var failure) && failure.ReplayEpoch == replayEpoch)
        {
            await StoreFailureThenRemoveOwnerlessReplayHold(partition, failure);
            return;
        }

        var read = await jobs.Read<JobStateWithLastHandledEvent>(job.Id);
        if (!read.TryGetResult(out var state))
        {
            KeepOwnerlessReplayHoldForNow(partition, epoch, "JobStateUnreadable");
            return;
        }

        if (state.HandledAllEvents)
        {
            // The job tells the clients that the replay ended before it reports, and it never got to its report.
            if (observerServiceClient is not null)
            {
                await observerServiceClient.EndReplayPartitionFor(new(_observerKey, Definition.Type), partition).WaitAsync(_ownerlessReplayTimeout, _clock);
            }

            var (handled, scanned, replayedEventTypes) = await ReplayObserverPartition.CoverageToReport(this, request, state);
            await this.PartitionReplayed(request, partition, handled, scanned, replayedEventTypes, job.Id);
            return;
        }

        var resumeAt = Definition.Type == ObserverType.Projection ? await NextAfterCheckpoint(job.Id, state) : EventSequenceNumber.First;
        await RepairUnfinishedReplay(partition, new(epoch), new(job.Id, replayEpoch, request, job.Created), resumeAt);
    }

    async Task<EventSequenceNumber> NextAfterCheckpoint(JobId jobId, JobStateWithLastHandledEvent job)
    {
        var steps = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).JobSteps;
        var listed = await steps.GetForJob(jobId);
        listed.RethrowError();
        var checkpoint = job.LastHandledEventSequenceNumber;
        foreach (var step in listed.AsT0)
        {
            var read = await steps.Read<HandleEventsForPartitionState>(jobId, step.Id.JobStepId);
            if (read.TryGetResult(out var progress) &&
                progress.LastSuccessfullyHandledEventSequenceNumber.IsActualValue &&
                (!checkpoint.IsActualValue || progress.LastSuccessfullyHandledEventSequenceNumber > checkpoint))
            {
                checkpoint = progress.LastSuccessfullyHandledEventSequenceNumber;
            }
        }

        return checkpoint.IsActualValue ? checkpoint.Next() : EventSequenceNumber.First;
    }

    async Task RepairUnfinishedReplay(Key partition, ReplayHold hold, StoredReplay? job, EventSequenceNumber projectionResumeAt)
    {
        if (Definition.Type == ObserverType.Reducer)
        {
            await RepairUnfinishedReducerReplay(partition, hold, job);
        }
        else if (Definition.Type == ObserverType.Projection && job is not null)
        {
            await FailThenRemoveOwnerlessReplayHold(partition, hold.Epoch, projectionResumeAt, job);
        }
        else
        {
            await FailInterruptedReplay(partition);
        }
    }

    /// <summary>
    /// Records that a partition has to be replayed again, and then removes the hold of the replay that stopped.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Starting the replay again is not decided here: for a reactor it repeats side effects. The hold can not stay either,
    /// because a replay asked for by an operator waits behind it. The quarantined failure keeps live delivery out instead.
    /// </remarks>
    async Task FailInterruptedReplay(Key partition)
    {
        if (Failures.TryGet(partition, out var counted) && counted.LastAttempt.Messages.SequenceEqual([InterruptedReplayReason]))
        {
            // Counted before, but the hold was not removed after it.
            await failures.WriteStateAsync();
        }
        else
        {
            await QuarantinePartitionWithoutPosition(partition, InterruptedReplayReason);
        }

        // A replay asked for while the partition was held takes the hold over.
        if (await StartPendingPartitionReplay(partition, EventSequenceNumber.Unavailable)) return;
        await RemoveOwnerlessReplayHold(partition);
    }

    async Task RepairUnfinishedReducerReplay(Key partition, ReplayHold hold, StoredReplay? job)
    {
        var epoch = hold.Epoch;
        var eventStore = storage.GetEventStore(_observerKey.EventStore);
        var rehearsal = BranchScope.TryParse(_observerKey.Namespace, out var scope) && scope.IsRehearsal;
        ReducerDefinition reducer;
        string? other = null;
        try
        {
            reducer = await eventStore.Reducers.Get(_observerKey.ObserverId.Value);
            if (!rehearsal && reducer.IsActive) other = await OtherBuilderOf(reducer.ReadModel);
            _reportedUnreadableDefinitions.Remove(partition);
        }
#pragma warning disable CA1031 // An unreadable definition leaves the partition held for the watchdog to recheck.
        catch (Exception)
#pragma warning restore CA1031
        {
            logger.KeepingReplayHoldWithUnreadableDefinition(_reportedUnreadableDefinitions.Add(partition) ? LogLevel.Warning : LogLevel.Debug, partition);
            RepairOwnerlessReplayLater(partition, epoch);
            return;
        }

        if (rehearsal || !reducer.IsActive)
        {
            await RemoveOwnerlessReplayHold(partition);
            return;
        }

        if (other is not null)
        {
            // The events its lost catch-up had not handled still have to reach the partition.
            if (HoldForLostCatchUpAgain(partition, refused: true))
            {
                await WriteStateAsync();
                return;
            }

            logger.ReleasingOwnerlessReplayOfSharedReadModel(partition, reducer.ReadModel, other);
            await RemoveOwnerlessReplayHold(partition);
            return;
        }

        if (observerServiceClient is null || !SettleWritesFloor.IsReached(clusterReleases))
        {
            KeepOwnerlessReplayHoldForNow(partition, epoch, "ClusterCanNotSettleWrites");
            return;
        }

        await observerServiceClient.SettleWritesFor(new(_observerKey, Definition.Type), partition).WaitAsync(_ownerlessReplayTimeout, _clock);
        if (job?.Request.ToSequenceNumber is null || job.Request.ToSequenceNumber == EventSequenceNumber.Max)
        {
            var eligibility = await PartitionRebuildEligibility.For(_observerKey, storage, clusterReleases).WaitAsync(_ownerlessReplayTimeout, _clock);
            if (eligibility.IsEligible)
            {
                if (job is null && !hold.TookClaimAway && _claimsTrusted)
                {
                    await BeginOwnerlessReplayWait(partition, epoch);
                    return;
                }

                await FailThenRemoveOwnerlessReplayHold(partition, epoch, EventSequenceNumber.First, job, rebuildsReadModel: true);
                return;
            }
        }

        var readModel = await eventStore.ReadModels.Get(reducer.ReadModel);
        var sink = await eventStore.GetNamespace(_observerKey.Namespace).Sinks.GetWithoutProvisioning(readModel);
        var position = await sink.GetLastHandledPosition(partition).WaitAsync(_ownerlessReplayTimeout, _clock);
        if (position.Outcome == LastHandledPositionOutcome.Unknown)
        {
            // After a wait the watchdog looks again on every tick; only the first look is news.
            if (hold.ReportedUnreadablePosition) return;

            logger.KeepingReplayHoldWithoutReadablePosition(partition);
            await RecommendReplayForHeldPartition();
            hold.ReportedUnreadablePosition = true;
            return;
        }

        var resumeAt = position.Outcome == LastHandledPositionOutcome.NoRow ? EventSequenceNumber.First : position.SequenceNumber.Next();
        await FailThenRemoveOwnerlessReplayHold(partition, epoch, resumeAt, job);
    }

    /// <summary>
    /// Finds another observer that builds the read model.
    /// </summary>
    /// <param name="readModel">The read model.</param>
    /// <returns>The other observer, or null when the reducer builds the read model alone.</returns>
    async Task<string?> OtherBuilderOf(ReadModelIdentifier readModel)
    {
        var eventStore = storage.GetEventStore(_observerKey.EventStore);
        var projections = await eventStore.Projections.GetAll();
        var reducers = await eventStore.Reducers.GetAll();
        var others = projections.Where(_ => _.ReadModel == readModel).Select(_ => _.Identifier.Value)
            .Concat(reducers.Where(_ => _.ReadModel == readModel).Select(_ => _.Identifier.Value));
        return others.FirstOrDefault(_ => _ != _observerKey.ObserverId.Value);
    }

    async Task FailThenRemoveOwnerlessReplayHold(Key partition, ulong? epoch, EventSequenceNumber resumeAt, StoredReplay? job, bool rebuildsReadModel = false)
    {
        // Without a stored job the failure carries no replay epoch, so only this activation knows it was already counted.
        if (epoch is not null &&
            _failuresCountedForReplays.TryGetValue(partition, out var countedFor) &&
            countedFor == epoch &&
            Failures.TryGet(partition, out var counted))
        {
            await StoreFailureThenRemoveOwnerlessReplayHold(partition, counted);
            return;
        }

        // An earlier failure only moves forward when a replay of every event type got past it.
        if (job?.Request.ReplaysAllEventTypes is not true &&
            Failures.TryGet(partition, out var earlier) &&
            earlier.LastAttempt.SequenceNumber.IsActualValue &&
            earlier.LastAttempt.SequenceNumber < resumeAt)
        {
            resumeAt = earlier.LastAttempt.SequenceNumber;
        }

        var upTo = job?.Request.ToSequenceNumber;
        if (resumeAt == EventSequenceNumber.First || upTo == EventSequenceNumber.Max) upTo = null;
        var attemptBefore = LastAttemptOn(partition);
        try
        {
            // The retry only rebuilds the read model when the failure carries a replay epoch, and a token can keep it from being recorded.
            var replayEpoch = job?.Epoch ?? (rebuildsReadModel ? new ReplayEpoch(Guid.NewGuid()) : null);
            var context = new PartitionFailureContext(ReplayEpoch: replayEpoch, ReplayUpTo: upTo)
            {
                RecoveryToken = rebuildsReadModel ? null : RetryStartReplayedBy(partition, job),
                ReplayJobId = job?.Id
            };
            await PartitionFailed(partition, resumeAt, _replayDidNotReport, string.Empty, FailureKind.Unknown, null, null, context);
        }
        finally
        {
            // The attempt is counted before it is stored, so it can be counted even when storing it throws.
            if (epoch is { } stamped && HasNewAttemptSince(partition, attemptBefore)) _failuresCountedForReplays[partition] = stamped;
        }

        // The hold only goes once the failure that takes over from it is recorded. A deferred partition refuses it for now.
        if (!HasNewAttemptSince(partition, attemptBefore))
        {
            KeepOwnerlessReplayHoldForNow(partition, epoch, "FailureNotRecorded");
            return;
        }

        await RemoveOwnerlessReplayHold(partition);
    }

    /// <summary>
    /// Gets the token of the retry start a stored replay job replayed past.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <param name="job">The stored job, if there is one.</param>
    /// <returns>The token, or null when the replay can not have covered it.</returns>
    /// <remarks>
    /// Without it the retry goes back to the earlier failure and handles events the replay already handled. Only a replay
    /// of every event from the first, created after the failure was last recorded, can have covered it. For a projection
    /// the resume position comes from that replay's own progress, so it did. For a reducer it comes from the stored row,
    /// which may be older than the replay: if the replay wrote nothing, the retry starts after the row and an event that
    /// failed below it is not handled again.
    /// </remarks>
    Guid? RetryStartReplayedBy(Key partition, StoredReplay? job) =>
        job is { Request: { ReplaysAllEventTypes: true } request } &&
        request.FromSequenceNumber == EventSequenceNumber.First &&
        Failures.TryGet(partition, out var failure) &&
        failure.LastAttempt.Occurred <= job.Created &&
        (failure.Deferral is not { } deferral || deferral.Since <= job.Created)
            ? failure.RetryStart?.Token
            : null;

    FailedPartitionAttempt? LastAttemptOn(Key partition) => Failures.TryGet(partition, out var failure) ? failure.Attempts.LastOrDefault() : null;

    /// <summary>
    /// Checks whether an attempt was recorded since an earlier look.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <param name="before">The last attempt at the earlier look.</param>
    /// <returns>True if there is a newer attempt, false if not.</returns>
    /// <remarks>
    /// The number of attempts does not tell: adding one can remove older ones.
    /// </remarks>
    bool HasNewAttemptSince(Key partition, FailedPartitionAttempt? before) =>
        LastAttemptOn(partition) is { } last && !ReferenceEquals(last, before);

    /// <summary>
    /// Stores a failure an earlier repair already counted, and then removes the hold.
    /// </summary>
    /// <param name="partition">The held partition.</param>
    /// <param name="failure">The failure that takes over from the hold.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The repair that counted it may have stopped before it registered the retry or stored the failure.
    /// </remarks>
    async Task StoreFailureThenRemoveOwnerlessReplayHold(Key partition, Concepts.Observation.FailedPartition failure)
    {
        // Only a replay can recover a lost catch-up, so it gets no retry.
        if (CanBeRetried(failure)) await RegisterRetryReminder(failure);
        await failures.WriteStateAsync();
        await RemoveOwnerlessReplayHold(partition);
    }

    async Task RemoveOwnerlessReplayHold(Key partition)
    {
        _failuresCountedForReplays.Remove(partition);
        _countsRemovedForReplay.Remove(partition);
        _replaysOfLostCatchUps.Remove(partition);
        if (!State.ReplayingPartitions.Remove(partition)) return;
        _partitionHoldsVersion++;
        RecordedHandlingState();
        await WriteStateAsync();

        // A replay asked for while the partition was held keeps live events out until it runs, so it starts now.
        await DrainCatchUpPartitionReplay(partition);
    }

    async Task RecommendReplayForHeldPartition() =>
        await GrainFactory.GetGrain<IRecommendationsManager>(0, new RecommendationsManagerKey(_observerKey.EventStore, _observerKey.Namespace))
            .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(
                "A partition stays held because the read model position of its reducer can not be read. Replaying the observer releases it.",
                new()
                {
                    ObserverId = _observerKey.ObserverId,
                    ObserverKey = _observerKey,
                    ObserverType = Definition.Type,
                    ChangeId = "held-partition-without-read-model-position"
                });

    sealed record StoredReplay(JobId Id, ReplayEpoch Epoch, ReplayObserverPartitionRequest Request, DateTimeOffset Created);

    sealed record ReplayHold(ulong? Epoch, EventSequenceNumber? HeldBackFrom = null)
    {
        public bool Reported { get; set; }

        public bool ReportedUnreadablePosition { get; set; }

        public long WaitingSince { get; init; }

        public bool TookClaimAway { get; init; }

        public TimeSpan WaitDuration { get; init; } = _longestWaitForReplayStart;
    }
}
