// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    readonly StalledObserverJobs _stalledJobs = new();
    readonly ReplayRestartBackoff _replayRestarts = new();

    /// <summary>
    /// Gets or sets the clock used to observe stalled job progress.
    /// </summary>
    internal TimeProvider StalledJobsTimeProvider { get; set; } = timeProvider ?? TimeProvider.System;

    bool CanNudgeStalledJobs => !IsQuarantined && _subscription.IsSubscribed && DependsOnObserverJobs;

    bool DependsOnObserverJobs => State.IsReplaying || State.CatchingUpPartitions.Count > 0 || Failures.HasFailedPartitions || _isPreparingCatchup;

    /// <summary>
    /// Resumes this observer's running jobs when step progress has stopped moving.
    /// </summary>
    /// <returns>A task that completes after scheduling the bounded resume attempts.</returns>
    internal async Task NudgeStalledJobs()
    {
        try
        {
            if (!CanNudgeStalledJobs)
            {
                return;
            }

            var jobs = await _jobsManager.GetUnfinishedJobs();
            if (IsQuarantined)
            {
                return;
            }

            var now = StalledJobsTimeProvider.GetUtcNow();
            var owned = jobs.Where(_ => IsResumableObserverJob(_, now));
            foreach (var id in _stalledJobs.Find(owned, now))
            {
                var job = jobs.FirstOrDefault(job => job.Id == id);
                var jobType = job?.Type ?? new JobType("unknown");
                var progress = job?.Progress;
                var concludedSteps = progress is null
                    ? (int?)null
                    : progress.SuccessfulSteps + progress.FailedSteps + progress.StoppedSteps + progress.UnreachableSteps;
                logger.ResumingStalledObserverJob(id, jobType, _observerId, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId, concludedSteps, progress?.TotalSteps);

                // The replay resume hook calls back into this observer (GetState/Replay), so awaiting it here would
                // deadlock the non-reentrant grain. The continuation runs on the activation scheduler.
                _ = ResumeStalledJob(id, jobType);
            }
        }
        catch (Exception exception)
        {
            logger.FindingStalledObserverJobsFailed(_observerId, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId, exception);
        }
    }

    bool IsResumableObserverJob(JobState job, DateTimeOffset now) =>
        job.Request is IObserverJobRequest request && request.ObserverKey == _observerKey &&
        !_concludedCatchUpJobs.Contains(job.Id) &&
        !JobLiveness.HasConcludedAllStepsLongAgo(job, now) &&
        (job.Request is not ReplayObserverRequest || State.RunningState == ObserverRunningState.Replaying);

    async Task ResumeStalledJob(JobId id, JobType jobType)
    {
        try
        {
            var result = await _jobsManager.ResumeIfRunning(id);
            if (result.TryGetResult(out var success))
            {
                if (success == ResumeJobSuccess.JobIsNotRunning)
                {
                    logger.StalledObserverJobNoLongerRunning(id, jobType, _observerId, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId);
                }

                return;
            }

            if (result.TryGetError(out var error) && error.Value is CannotResumeJobError.Unknown)
            {
                logger.ResumingStalledObserverJobWillRetry(id, jobType, _observerId, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId);
                _stalledJobs.RetryOnNextTick(id);
                return;
            }

            if (error?.Value is CannotResumeJobError.JobCannotBeResumed)
            {
                // The job reads as running but all that is left of it is stopped steps (a shutdown cancelled them before the job
                // recorded it). Automatic resume only restarts scheduled or running steps, so this job can never run again, yet it
                // still counts as live and keeps the observer from replaying: stop it, and the watchdog starts a fresh one.
                logger.StoppingObserverJobThatCannotBeResumed(id, jobType, _observerId, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId);
                await _jobsManager.Stop(id);
                return;
            }

            logger.StalledObserverJobNotResumed(id, jobType, _observerId, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId, error?.Value.ToString() ?? "unknown");
        }
        catch (Exception exception)
        {
            logger.ResumingStalledObserverJobFailed(id, jobType, _observerId, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId, exception);
            _stalledJobs.RetryOnNextTick(id);
        }
    }
}
