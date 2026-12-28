// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Claims;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Continues the replay of partitions that a replay of a reactor left before their last event.
/// </content>
/// <remarks>
/// A continued partition is held by a <see cref="ClaimHolderKind.PartitionReplay"/> claim that names the replay job it goes on
/// from and its first unread event. No other partition replay names a job in its claim. The claim is stored together with the
/// hold, so the partition always has one owner: the job with the epoch of the claim, or else this observer, which starts one.
/// </remarks>
public partial class Observer
{
    const int MaximumContinuedReplayStarts = 3;

    readonly Dictionary<Key, (EventSequenceNumber From, int Starts, ReplayObserverPartitionRequest Request)> _continuedReplayStarts = [];
    bool _isContinuingReplays;
    bool _continuesReplaysAgain;

    IJobStorage ReplayJobs => storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs;

    bool CanContinueReplays =>
        !IsRetired && !_removed && KeyOwnsDefinition && !IsQuarantined && !IsObserverReplaying() &&
        _subscription.IsSubscribed && !IsWithoutClient;

    [LoggerMessage(LogLevel.Warning, "Replay job {JobId} is gone, so it is unknown which events it left unread. The replay is not concluded and starts again")]
    static partial void ReplayToConcludeNotFound(ILogger logger, JobId jobId);

    [LoggerMessage(LogLevel.Warning, "Replay job {JobId} left events unread, and a server of an earlier release in the cluster can not continue them. The replay is not concluded and starts again")]
    static partial void ReplayNotContinuedBesideEarlierRelease(ILogger logger, JobId jobId);

    [LoggerMessage(LogLevel.Warning, "Replay job {JobId} left {Count} partitions before their last event. Their replay continues up to {Through}")]
    static partial void ContinuingUnfinishedReplay(ILogger logger, JobId jobId, int count, EventSequenceNumber through);

    [LoggerMessage(LogLevel.Warning, "Replay job {JobId} that partition {Partition} continues can no longer be used. The events from {From} are delivered by a catch-up")]
    static partial void ReleasingContinuedReplay(ILogger logger, JobId jobId, Key partition, EventSequenceNumber from);

    [LoggerMessage(LogLevel.Warning, "Replay job {JobId} that partition {Partition} continues is gone, so it is unknown where the replay ends. The partition is quarantined at {From} until it is replayed")]
    static partial void ContinuedReplayLostItsEnd(ILogger logger, JobId jobId, Key partition, EventSequenceNumber from);

    [LoggerMessage(LogLevel.Warning, "Could not continue the replay of partition {Partition}. It is tried again")]
    static partial void ContinuingReplayFailed(ILogger logger, Exception? exception, Key partition);

    static EventSequenceNumber FirstUnreadEventOf(IncompletePartition partition) =>
        partition.LastHandledEventSequenceNumber.IsActualValue
            ? partition.LastHandledEventSequenceNumber.Next()
            : partition.StartEventSequenceNumber;

    static EventSequenceNumber FirstUnreadEventAfter(EventSequenceNumber lastHandled, EventSequenceNumber start) =>
        lastHandled.IsActualValue && lastHandled >= start ? lastHandled.Next() : start;

    PartitionClaim? ContinuedReplayOf(Key partition) =>
        State.ReplayingPartitions.Contains(partition) &&
        _shadowClaims.ClaimFor(partition) is { Holder: ClaimHolderKind.PartitionReplay, Job: { } job } claim &&
        job != JobId.NotSet
            ? claim
            : null;

    async Task<JobStateWithLastHandledEvent?> ReadReplayJob(JobId jobId)
    {
        var read = await ReplayJobs.Read<JobStateWithLastHandledEvent>(jobId);
        if (read.TryGetError(out var error) && error == Cratis.Choreography.Storage.Jobs.JobError.NotFound) return null;
        read.RethrowError();
        if (read.TryGetResult(out var job)) return job;
        throw new InvalidOperationException($"Could not read replay job {jobId} for observer {_observerKey}: {error}.");
    }

    /// <summary>
    /// Reads what a replay that is about to be concluded left unread.
    /// </summary>
    /// <param name="jobId">The replay job.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event the replay handled.</param>
    /// <param name="replayStartedAt">When the replay started, which only a replay that handled everything reports.</param>
    /// <returns>Whether the replay can be concluded, and its job when it left partitions unread.</returns>
    /// <remarks>An error while reading is thrown, so that the replay is not concluded and nothing has changed.</remarks>
    async Task<(bool CanConclude, JobStateWithLastHandledEvent? Unfinished)> ReadUnfinishedReplay(JobId jobId, EventSequenceNumber lastHandledEventSequenceNumber, DateTimeOffset replayStartedAt)
    {
        if (jobId == JobId.NotSet || replayStartedAt != DateTimeOffset.MinValue || Definition.Type != ObserverType.Reactor) return (true, null);

        var job = await ReadReplayJob(jobId);
        if (job is null)
        {
            // Without any handled event the observer starts over from the first event, which leaves nothing out.
            if (!lastHandledEventSequenceNumber.IsActualValue) return (true, null);
            ReplayToConcludeNotFound(logger, jobId);
            return (false, null);
        }

        if (job is not { IncompletePartitions.Count: > 0, ReplayEndSequenceNumber.IsActualValue: true }) return (true, null);
        if (ContinuedReplaysFloor.IsReached(clusterReleases)) return (true, job);

        // This observer can activate on a silo of an earlier release next, which would lose the unread events.
        ReplayNotContinuedBesideEarlierRelease(logger, jobId);
        return (false, null);
    }

    /// <summary>
    /// Stores the cursor behind an unfinished replay together with the holds of the partitions it left unread, in one write.
    /// </summary>
    /// <param name="jobId">The replay job.</param>
    /// <param name="replay">The state of the replay job.</param>
    /// <param name="before">The state of the observer before it began to conclude the replay.</param>
    /// <returns>Awaitable task.</returns>
    async Task StoreUnfinishedReplay(JobId jobId, JobStateWithLastHandledEvent replay, ObserverState before)
    {
        var (claims, wide, revision) = _shadowClaims.Snapshot();
        HoldUnreadPartitions(jobId, replay);
        try
        {
            await WriteStateAsync();
        }
        catch
        {
            // The replay is not over until this is stored, so its job keeps the observer and can report again. The cursor goes
            // back as well: any later write would otherwise store it past the unread events without their holds.
            _shadowClaims = ShadowClaimLedger.RestoreReadable(claims, wide, revision);
            State = State with
            {
                RunningState = before.RunningState,
                IsReplaying = before.IsReplaying,
                LastHandledEventSequenceNumber = before.LastHandledEventSequenceNumber,
                NextEventSequenceNumber = before.NextEventSequenceNumber,
                ReplayingPartitions = new HashSet<Key>()
            };
            throw;
        }
    }

    /// <summary>
    /// Checks whether the retry of a failed partition delivers everything a replay left unread in it.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <param name="replays">The replay job that left the events unread, and the job that continued it.</param>
    /// <returns>True when one of the jobs recorded the failure.</returns>
    /// <remarks>
    /// A replay stops at the event it fails on, and recording that failure never moves the start of the retry past it. A
    /// failure from before the replay can start after unread events; a replay that gets past it settles it.
    /// </remarks>
    bool IsRetriedForReplay(Key partition, params JobId?[] replays) =>
        Failures.TryGet(partition, out var failure) &&
        failure.ReplayEpoch is { } epoch &&
        RetryStartOf(failure).IsActualValue &&
        replays.Any(replay => replay is not null && replay.Value == epoch.Value);

    (Key Partition, EventSequenceNumber From)[] UnreadPartitionsOf(JobId jobId, JobStateWithLastHandledEvent replay) =>
        replay.IncompletePartitions!
            .Where(_ => !IsRetriedForReplay(_.Partition, jobId))
            .Select(_ => (_.Partition, From: FirstUnreadEventOf(_)))
            .Where(_ => _.From <= replay.ReplayEndSequenceNumber)
            .DistinctBy(_ => _.Partition)
            .ToArray();

    async Task<bool> PersistUnclaimedReplayRetries(JobId jobId, JobStateWithLastHandledEvent replay)
    {
        await _alertMutationLock.WaitAsync();
        List<(FailedPartition Failure, FailedPartitionRetryStart? Previous)> rewound = [];
        var saved = false;
        try
        {
            // The fallback catch-up skips failed partitions, so their retries must own the unread events.
            foreach (var (partition, from) in UnreadPartitionsOf(jobId, replay))
            {
                if (!Failures.TryGet(partition, out var failure) || RetryStartOf(failure) <= from) continue;
                rewound.Add((failure, failure.RetryStart));
                failure.RetryStart = new(from, Guid.NewGuid());
            }

            saved = rewound.Count == 0 || await WriteFailedPartitions();
            return saved;
        }
        finally
        {
            if (!saved)
            {
                foreach (var (failure, previous) in rewound) failure.RetryStart = previous;
            }

            _alertMutationLock.Release();
        }
    }

    /// <summary>
    /// Moves the cursor behind an unfinished replay and holds the partitions it left unread. The caller stores both in one write.
    /// </summary>
    /// <param name="jobId">The replay job.</param>
    /// <param name="replay">The state of the replay job.</param>
    void HoldUnreadPartitions(JobId jobId, JobStateWithLastHandledEvent replay)
    {
        var end = replay.ReplayEndSequenceNumber;

        var unread = UnreadPartitionsOf(jobId, replay);

        var next = end.Next();
        if (unread.Length > 0 && !CanGrantClaims())
        {
            // Without claims nothing would remember what is unread, so the catch-up reads it again.
            next = unread.MinBy(_ => _.From.Value).From;
            unread = [];
        }

        State = State with { NextEventSequenceNumber = next };

        if (unread.Length == 0) return;

        ContinuingUnfinishedReplay(logger, jobId, unread.Length, end);
        GuardShadowClaims(_shadowClaims.HandOverObserverWide);
        foreach (var (partition, from) in unread)
        {
            Skips.JobStarted(partition);
            State.ReplayingPartitions.Add(partition);
            GuardShadowClaims(() => ReportShadowDivergences(_shadowClaims.Grant(partition, ClaimHolderKind.PartitionReplay, jobId, from)));
        }

        InvalidateLagGauge();
    }

    /// <summary>
    /// Finds the first event the job of a continued replay left unread.
    /// </summary>
    /// <param name="claim">The claim of the continued replay.</param>
    /// <param name="jobId">The job that reports the end of the replay.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event the job reports as handled.</param>
    /// <returns>The first unread event, or null when the job handled everything or a retry owns the rest.</returns>
    /// <remarks>An error while reading is thrown, so that the replay is not concluded and nothing has changed.</remarks>
    async Task<EventSequenceNumber?> FindUnreadPartOfContinuedReplay(PartitionClaim claim, JobId jobId, EventSequenceNumber lastHandledEventSequenceNumber)
    {
        var job = await ReadReplayJob(jobId);
        return job?.HandledAllEvents is true || IsRetriedForReplay(claim.Partition, claim.Job, jobId)
            ? null
            : FirstUnreadEventAfter(lastHandledEventSequenceNumber, claim.ResumePosition);
    }

    /// <summary>
    /// Takes a continued replay back from the job that ran it, and lets a new job go on from the given event.
    /// </summary>
    /// <param name="claim">The claim of the continued replay.</param>
    /// <param name="from">The first unread event.</param>
    /// <returns>Awaitable task.</returns>
    async Task HoldContinuedReplay(PartitionClaim claim, EventSequenceNumber from)
    {
        _partitionReplayJobs.Remove(claim.Partition);
        await GrantContinuedReplay(claim.Partition, claim.Job!, from);
        ScheduleOwnerlessReplayRepair([]);
    }

    async Task<ulong?> GrantContinuedReplay(Key partition, JobId origin, EventSequenceNumber from)
    {
        State.ReplayingPartitions.Add(partition);
        _partitionHoldsVersion++;
        if (!CanGrantClaims()) return null;

        ClaimEpoch? epoch = null;
        GuardShadowClaims(() =>
        {
            ReportShadowDivergences(_shadowClaims.Grant(partition, ClaimHolderKind.PartitionReplay, origin, from));
            epoch = _shadowClaims.ClaimFor(partition)?.Epoch;
        });
        var scope = new ObserverJobScope(ClaimHolderKind.PartitionReplay, partition);
        return (await PersistedEpochs([(scope, epoch)])).GetValueOrDefault(scope);
    }

    /// <summary>
    /// Starts jobs for the continued replays that have none, as many as may run at once.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Everything is decided from the stored claims and jobs, so it does not matter which activation held the partitions.
    /// Without a client nothing starts and the partitions stay held; the watchdog looks again.
    /// </remarks>
    async Task ContinueReplays()
    {
        if (_isContinuingReplays)
        {
            _continuesReplaysAgain = true;
            return;
        }

        if (!CanContinueReplays) return;
        var claims = State.ReplayingPartitions.Select(ContinuedReplayOf).OfType<PartitionClaim>().ToArray();
        if (claims.Length == 0) return;

        _isContinuingReplays = true;
        try
        {
            var maximum = Math.Max(1, (await configurationProvider.GetFor(_observerKeyText)).MaxConcurrentPartitions);
            var listed = await ReplayJobs.GetJobs(new JobQuery { Take = 0 });
            listed.RethrowError();
            var epochs = claims.ToDictionary(_ => _.Partition, _ => _.Epoch.Value);
            var jobs = listed.AsT0
                .Where(_ => _.Request is ReplayObserverPartitionRequest request && epochs.TryGetValue(request.Key, out var epoch) && IsReplayOf(_, request.Key, epoch))
                .DistinctBy(_ => ((ReplayObserverPartitionRequest)_.Request).Key)
                .ToDictionary(_ => ((ReplayObserverPartitionRequest)_.Request).Key);
            var running = jobs.Values.PartitionsHeldBy<ReplayObserverPartitionRequest>(_observerKey, DateTimeOffset.UtcNow, State);
            var slots = maximum - running.Count;
            var origins = new Dictionary<JobId, JobStateWithLastHandledEvent?>();
            foreach (var claim in claims.Where(_ => !running.Contains(_.Partition)))
            {
                if (slots <= 0 || !CanContinueReplays) return;
                if (await ContinueReplay(claim, jobs.GetValueOrDefault(claim.Partition), origins)) slots--;
            }
        }
#pragma warning disable CA1031 // The partitions stay held, and the watchdog tries again.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            ContinuingReplayFailed(logger, exception, claims[0].Partition);
        }
        finally
        {
            _isContinuingReplays = false;
            if (_continuesReplaysAgain)
            {
                _continuesReplaysAgain = false;
                ScheduleOwnerlessReplayRepair([]);
            }
        }
    }

    /// <summary>
    /// Settles a continued replay that no running job owns, or starts a job for it.
    /// </summary>
    /// <param name="claim">The claim of the continued replay.</param>
    /// <param name="job">The job that ran under the claim, if it is stored.</param>
    /// <param name="origins">The replay jobs read so far.</param>
    /// <returns>True if a job was started; false otherwise.</returns>
    async Task<bool> ContinueReplay(PartitionClaim claim, JobState? job, Dictionary<JobId, JobStateWithLastHandledEvent?> origins)
    {
        var partition = claim.Partition;
        try
        {
            if (!IsCurrentContinuedReplay(claim)) return false;
            if (job?.WasEverPrepared() is true)
            {
                var ended = await ReadReplayJob(job.Id);
                if (ended?.HandledAllEvents is true)
                {
                    await RepairReplayOfStoredJob(ReplayJobs, partition, job, claim.Epoch.Value);
                    return false;
                }

                if (ended is not null)
                {
                    var next = await NextAfterCheckpoint(job.Id, ended);
                    if (next > claim.ResumePosition) claim = claim with { ResumePosition = next };
                }
            }

            if (IsRetriedForReplay(partition, claim.Job!, job?.Id) && IsCurrentContinuedReplay(claim) && Failures.TryGet(partition, out var failure))
            {
                await StoreFailureThenRemoveOwnerlessReplayHold(partition, failure);
                return false;
            }

            if (!origins.TryGetValue(claim.Job!, out var origin))
            {
                origin = await ReadReplayJob(claim.Job!);
                origins[claim.Job!] = origin;
            }

            // Another turn may have settled the partition while the jobs were read.
            return IsCurrentContinuedReplay(claim) && await StartContinuedReplay(claim, origin, job?.Request as ReplayObserverPartitionRequest);
        }
#pragma warning disable CA1031 // One partition that can not be continued now must not keep the others waiting.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            ContinuingReplayFailed(logger, exception, partition);
            return false;
        }
    }

    bool IsCurrentContinuedReplay(PartitionClaim claim) => ContinuedReplayOf(claim.Partition)?.Epoch == claim.Epoch;

    async Task<bool> StartContinuedReplay(PartitionClaim claim, JobStateWithLastHandledEvent? origin, ReplayObserverPartitionRequest? earlierRequest)
    {
        var partition = claim.Partition;
        var from = claim.ResumePosition;
        if (!Definition.IsReplayable || !_claimsTrusted)
        {
            ReleasingContinuedReplay(logger, claim.Job!, partition, from);
            await ReleasePartitionReplay(partition, from, claim.Epoch.Value);
            return false;
        }

        var hasStarted = _continuedReplayStarts.TryGetValue(partition, out var earlier);
        earlierRequest ??= hasStarted ? earlier.Request : null;

        // The job cleanup removes an old replay job even when partitions still continue it. The last job that continued this
        // partition read up to the same event.
        var through = origin?.ReplayEndSequenceNumber ?? EventSequenceNumber.Unavailable;
        if (!through.IsActualValue) through = earlierRequest?.ToSequenceNumber ?? EventSequenceNumber.Unavailable;
        if (!through.IsActualValue)
        {
            // Without the end, replayed events would reach the reactor as new ones.
            ContinuedReplayLostItsEnd(logger, claim.Job!, partition, from);
            await FailInterruptedReplay(partition);
            return false;
        }

        if (from > through)
        {
            await ReleasePartitionReplay(partition, through.Next(), claim.Epoch.Value);
            return false;
        }

        var (eventTypes, readerScope) = origin?.Request is ReplayObserverRequest replay
            ? (replay.EventTypes, replay.ReaderScope)
            : (earlierRequest?.EventTypes ?? Definition.EventTypes, earlierRequest?.ReaderScope ?? ReaderScope);
        var request = new ReplayObserverPartitionRequest(_observerKey, Definition.Type, partition, from, through, eventTypes)
        {
            ReaderScope = readerScope,

            // Later events reach the partition as new, through the catch-up that follows the replay.
            HeldBackFrom = through.Next()
        };

        var starts = hasStarted && earlier.From == from ? earlier.Starts : 0;
        if (starts >= MaximumContinuedReplayStarts)
        {
            await FailThenRemoveOwnerlessReplayHold(partition, claim.Epoch.Value, from, new(claim.Job!, new ReplayEpoch(claim.Job!.Value), request, DateTimeOffset.UtcNow));
            return false;
        }

        Skips.JobStarted(partition);
        using var start = BeginPartitionJobStart(isReplay: true);
        _partitionReplayJobs.Remove(partition);

        // A new epoch for every start: a job of an earlier start that is only stored now finds that it lost the partition.
        if (await GrantContinuedReplay(partition, claim.Job!, from) is not { } epoch) return false;

        // Counted before the answer, so that starts whose answer is lost are bounded as well.
        _continuedReplayStarts[partition] = (from, starts + 1, request);
        var result = await _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(request with { OwnershipEpoch = epoch });
        if (result?.TryGetResult(out var jobId) is true)
        {
            if (ContinuedReplayOf(partition)?.Epoch.Value == epoch) _partitionReplayJobs[partition] = jobId;
            return true;
        }

        // A start that was not admitted ran nothing, for example because the client left.
        if (result is not null && result.TryGetError(out var error) && error == StartJobError.NotAdmitted)
        {
            _continuedReplayStarts[partition] = (from, starts, request);
        }

        return false;
    }
}
