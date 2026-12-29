// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    readonly Dictionary<JobId, WaitingReplayRemoval> _waitingReplayRemovals = [];
    readonly HashSet<JobId> _blockingJobsOfWaitingReplay = [];
    readonly ReplayRestartBackoff _waitingReplayStarts = new(backOffAfterFirstAttempt: true);
    JobId _lastWaitingReplayResume = JobId.NotSet;
    bool _waitingReplayHadBlockers;
    ulong? _blockedWaitingReplayEpoch;

    /// <summary>
    /// Gets whether the listed job must leave storage before the waiting replay can proceed.
    /// </summary>
    /// <param name="job">The listed replay job of this observer.</param>
    /// <param name="epoch">The epoch of the waiting request.</param>
    /// <param name="now">The time to use for the job's liveness check.</param>
    /// <returns>True if the new replay must wait for this job.</returns>
    internal static bool BlocksWaitingReplay(JobState job, ulong epoch, DateTimeOffset now) =>
        ((ReplayObserverRequest)job.Request).OwnershipEpoch != epoch ||
        job.Status == JobStatus.Removing ||
        (!job.IsLive(now) && !(job.Status == JobStatus.Stopped && job.StopFinalized && job.WasEverPrepared()));

    /// <summary>
    /// Keeps the state that won while Replay entry was awaiting storage or the job boundary.
    /// </summary>
    /// <returns>The observer's current state.</returns>
    internal ObserverState KeepCurrentReplayRequest() => State;

    /// <summary>
    /// Reads outstanding replay jobs for this observer without mistaking a failed read for an empty list.
    /// </summary>
    /// <returns>The listed jobs, or null when their state could not be established.</returns>
    internal async Task<IImmutableList<JobState>?> ReadJobsForWaitingReplay()
    {
        try
        {
            var jobs = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetOutstandingJobsOf<IReplayObserver>();
            if (jobs.TryGetException(out var exception))
            {
                WaitingReplayLookupFailed(logger, exception);
                return null;
            }

            if (jobs.AsT0.Any(job => job.Request is not ReplayObserverRequest))
            {
                WaitingReplayJobIsUnreadable(logger);
                return null;
            }

            return jobs.AsT0.Where(job => ((ReplayObserverRequest)job.Request).ObserverKey == _observerKey).ToImmutableList();
        }
        catch (Exception exception)
        {
            WaitingReplayLookupFailed(logger, exception);
            return null;
        }
    }

    /// <summary>
    /// Remembers jobs that cannot drive the waiting request even if they were stamped with its epoch. Their cancellation
    /// reports finish those jobs, not the request whose job has not yet been chosen.
    /// </summary>
    /// <param name="epoch">The epoch of the waiting replay.</param>
    /// <param name="blockers">The jobs blocking it.</param>
    internal void RecordWaitingReplayBlockers(ulong epoch, IEnumerable<JobState> blockers)
    {
        if (_blockedWaitingReplayEpoch != epoch)
        {
            _blockedWaitingReplayEpoch = epoch;
            _blockingJobsOfWaitingReplay.Clear();
        }

        foreach (var blocker in blockers)
        {
            _waitingReplayHadBlockers = true;
            if (((ReplayObserverRequest)blocker.Request).OwnershipEpoch == epoch) _blockingJobsOfWaitingReplay.Add(blocker.Id);
        }
    }

    /// <summary>
    /// Holds back subsequent watchdog attempts to start or resume the waiting replay.
    /// </summary>
    /// <param name="job">The job being resumed, or <see cref="JobId.NotSet"/> when starting a new one.</param>
    internal void RecordWaitingReplayStartAttempt(JobId job)
    {
        _lastWaitingReplayResume = job;
        var attempt = _waitingReplayStarts.Record(StalledJobsTimeProvider.GetUtcNow());
        if (attempt > 1)
        {
            WatchdogStartingWaitingReplayWithBackoff(logger, attempt, _waitingReplayStarts.NextDelay);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Starting the requested replay has been attempted {Attempts} times. The next attempt is held back for {Delay}.")]
    static partial void WatchdogStartingWaitingReplayWithBackoff(ILogger logger, int attempts, TimeSpan delay);

    [LoggerMessage(LogLevel.Warning, "Could not read outstanding replay jobs; the requested replay is still waiting")]
    static partial void WaitingReplayLookupFailed(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "An outstanding replay job has no readable replay request; the requested replay is still waiting")]
    static partial void WaitingReplayJobIsUnreadable(ILogger logger);

    [LoggerMessage(LogLevel.Warning, "Replay request waits for job {Job} in status {Status}; asking for removal (attempt {Attempt})")]
    static partial void RemovingReplayBlockingRequest(ILogger logger, JobId job, JobStatus status, int attempt);

    [LoggerMessage(LogLevel.Warning, "Could not remove replay job {Job}; the requested replay is still waiting")]
    static partial void WaitingReplayRemovalFailed(ILogger logger, JobId job, Exception exception);

    bool IsReportFromBlockingReplay(ulong? epoch, JobId job) =>
        HasRequestedReplayWaiting && _blockedWaitingReplayEpoch == epoch && _blockingJobsOfWaitingReplay.Contains(job);

    async Task CheckWaitingReplay()
    {
        if (StartableWaitingReplayEpoch is not { } epoch) return;
        var jobs = await ReadJobsForWaitingReplay();
        if (jobs is null || StartableWaitingReplayEpoch != epoch) return;

        var livenessTime = DateTimeOffset.UtcNow;
        var blockers = jobs.Where(job => BlocksWaitingReplay(job, epoch, livenessTime)).ToArray();
        RecordWaitingReplayBlockers(epoch, blockers);
        ForgetCompletedRemovals(blockers);
        if (blockers.Length != 0)
        {
            RequestBlockingReplayRemovals(epoch, blockers);
            return;
        }

        if (_waitingReplayHadBlockers) ResetWaitingReplayStartBackoff();

        if (_waitingReplayStarts.IsDue(StalledJobsTimeProvider.GetUtcNow()) || CanTakeOverWaitingReplayJob(jobs, livenessTime))
        {
            await RetryWaitingReplay(epoch, jobs);
        }
    }

    /// <summary>
    /// Gets whether a job already listed can take over the waiting replay without waiting for the start delay.
    /// </summary>
    /// <param name="jobs">The jobs of the observer.</param>
    /// <param name="now">The time to judge liveness at.</param>
    /// <returns>True if one can.</returns>
    /// <remarks>
    /// A live job needs no start. A newly listed stopped job may also own the waiting epoch, but retrying
    /// a resume that already failed for that job must wait for the delay.
    /// </remarks>
    bool CanTakeOverWaitingReplayJob(IImmutableList<JobState> jobs, DateTimeOffset now) =>
        jobs.Any(job => job.IsLive(now)) ||
        (jobs.Count > 0 && jobs[0] is { Status: JobStatus.Stopped } stopped && stopped.Id != _lastWaitingReplayResume);

    void ResetWaitingReplayStartBackoff()
    {
        _waitingReplayStarts.Reset();
        _lastWaitingReplayResume = JobId.NotSet;
        _waitingReplayHadBlockers = false;
    }

    void ForgetCompletedRemovals(JobState[] blockers)
    {
        var completed = _waitingReplayRemovals.Where(entry => entry.Value.Completion.IsCompleted && !blockers.Any(blocker => blocker.Id == entry.Key));
        foreach (var (job, _) in completed.ToArray())
        {
            _waitingReplayRemovals.Remove(job);
        }
    }

    void RequestBlockingReplayRemovals(ulong epoch, JobState[] blockers)
    {
        var now = StalledJobsTimeProvider.GetUtcNow();
        foreach (var job in blockers)
        {
            if (StartableWaitingReplayEpoch != epoch) return;
            RequestBlockingReplayRemoval(job, now);
        }
    }

    async Task RetryWaitingReplay(ulong epoch, IImmutableList<JobState> jobs)
    {
        var replay = (await GetStates()).OfType<Replay>().First();
        if (StartableWaitingReplayEpoch != epoch) return;
        replay.CheckedWaitingJobs = (epoch, jobs);
        try
        {
            await TransitionTo<Routing>();
        }
        finally
        {
            replay.CheckedWaitingJobs = null;
        }
    }

    void RequestBlockingReplayRemoval(JobState job, DateTimeOffset now)
    {
        if (!_waitingReplayRemovals.TryGetValue(job.Id, out var removal))
        {
            removal = new WaitingReplayRemoval();
            _waitingReplayRemovals.Add(job.Id, removal);
        }

        if (!removal.Completion.IsCompleted || !removal.Backoff.IsDue(now)) return;
        var attempt = removal.Backoff.Record(now);
        RemovingReplayBlockingRequest(logger, job.Id, job.Status, attempt);
        removal.Completion = DeleteBlockingReplay(job.Id);
    }

    async Task DeleteBlockingReplay(JobId job)
    {
        try
        {
            // A step may be waiting for this observer to answer its report. The watchdog never awaits this call.
            await _jobsManager.Delete(job);
        }
        catch (Exception exception)
        {
            WaitingReplayRemovalFailed(logger, job, exception);
        }
    }

    sealed class WaitingReplayRemoval
    {
        public ReplayRestartBackoff Backoff { get; } = new(backOffAfterFirstAttempt: true);
        public Task Completion { get; set; } = Task.CompletedTask;
    }
}
