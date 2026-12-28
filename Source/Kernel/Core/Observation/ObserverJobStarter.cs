// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Runs one attempt to start or resume the job owning an observer's work, as driven by
/// <see cref="JobsManagerExtensions.StartOrResumeObserverJobReportingDrops{TJob, TRequest}"/>.
/// </summary>
/// <typeparam name="TJob">The type of the job.</typeparam>
/// <typeparam name="TRequest">The type of the observer request.</typeparam>
internal sealed class ObserverJobStarter<TJob, TRequest>
    where TJob : IJob<TRequest>
    where TRequest : class, IObserverJobRequest
{
    /// <summary>
    /// Gets the jobs manager.
    /// </summary>
    internal required IJobsManager JobsManager { get; init; }

    /// <summary>
    /// Gets the logger.
    /// </summary>
    internal required ILogger Logger { get; init; }

    /// <summary>
    /// Gets the callback creating the request, called after the existing jobs have been looked up.
    /// </summary>
    internal required Func<TRequest> CreateRequest { get; init; }

    /// <summary>
    /// Gets the predicate selecting which existing requests belong to this attempt.
    /// </summary>
    internal required Func<TRequest, bool> RequestPredicate { get; init; }

    /// <summary>
    /// Gets the callback for when there already is a running job.
    /// </summary>
    internal required Func<Task> OnAlreadyRunningJob { get; init; }

    /// <summary>
    /// Gets the optional callback restoring the delivery scope of the running job.
    /// </summary>
    internal Func<JobState, Task>? RestoreRunningJob { get; init; }

    /// <summary>
    /// Gets the callback for when a job is about to be resumed.
    /// </summary>
    internal required Func<Task> OnResume { get; init; }

    /// <summary>
    /// Gets the callback for when a new job is about to be started.
    /// </summary>
    internal required Func<Task> OnStartNew { get; init; }

    /// <summary>
    /// Gets the callback for when a stopped job refused to resume.
    /// </summary>
    internal required Func<Task> OnResumeRefused { get; init; }

    /// <summary>
    /// Gets the optional jobs that have already reported their work as done.
    /// </summary>
    internal ICollection<JobId>? ConcludedJobs { get; init; }

    /// <summary>
    /// Gets the most never-prepared stopped jobs to delete; 0 drops none.
    /// </summary>
    internal int MaxJobsToDrop { get; init; }

    /// <summary>
    /// Gets the optional callback with the number of jobs that were deleted.
    /// </summary>
    internal Action<int>? OnJobsDropped { get; init; }

    /// <summary>
    /// Gets the optional callback stamping the request with its claim before the job is started.
    /// </summary>
    internal Func<TRequest, Task<TRequest>>? StampBeforeStart { get; init; }

    /// <summary>
    /// Gets the optional check for a request carrying an ownership epoch its claim no longer holds.
    /// </summary>
    internal Func<IObserverJobRequest, bool>? IsObsolete { get; init; }

    /// <summary>
    /// Gets the optional jobs from a successful storage lookup, already checked for work that would block this start.
    /// </summary>
    internal IImmutableList<JobState>? KnownJobs { get; init; }

    /// <summary>
    /// Gets the optional check for whether a job may still be resumed or started once the existing jobs have been looked up.
    /// </summary>
    internal Func<bool>? CanStart { get; init; }

    /// <summary>
    /// Gets the optional callback immediately before attempting to start a new job or resume the given job.
    /// </summary>
    internal Action<JobId>? OnJobStartAttempt { get; init; }

    /// <summary>
    /// Gets the optional check for a job whose claim belongs to other work. Such a job is only taken when no other job is running.
    /// </summary>
    internal Func<JobState, bool>? IsSuperseded { get; init; }

    /// <summary>
    /// Starts or resumes the job.
    /// </summary>
    /// <returns>The <see cref="JobId"/> of the running, resumed, or newly started job; or <see cref="JobId.NotSet"/> if no job could be started.</returns>
    internal async Task<JobId> Run()
    {
        var jobs = KnownJobs ?? await JobsManager.GetOutstandingJobsOf<TJob>();
        if (KnownJobs is not null && CanStart?.Invoke() == false) return JobId.NotSet;
        var request = CreateRequest();
        var observerKey = request.ObserverKey;

        // The exclusion is read after the lookup, so it covers jobs that concluded while it was in flight. A listing is no
        // evidence that a concluded job has finished - the jobs manager reports a failed lookup as an empty listing - so
        // nothing is forgotten here. The filter runs to completion before anything else is awaited.
        jobs = SelectJobsOfTheObserver(jobs, request);
        var now = DateTimeOffset.UtcNow;
        if (KnownJobs is null)
        {
            jobs = await DeleteAbandonedJobs(jobs, now, observerKey);
        }
        else if (jobs.Any(job => job.Status == JobStatus.Removing || (!job.IsLive(now) && !(IsResumable(job) && job.StopFinalized && job.WasEverPrepared()))))
        {
            // The checked snapshot can age between the read and selection. Do not create another job beside it.
            return JobId.NotSet;
        }

        var liveJobs = jobs.Where(job => job.IsLive(now)).ToArray();
        var alreadyRunningJob = liveJobs.FirstOrDefault(job => !(IsSuperseded?.Invoke(job) ?? false)) ?? liveJobs.FirstOrDefault();
        if (alreadyRunningJob is not null)
        {
            return await ReportRunningJob(alreadyRunningJob, observerKey);
        }

        var pausedJobs = jobs.Where(IsResumable).ToList();
        if (MaxJobsToDrop > 0 && !await TryDropJobsThatCanNeverResume(pausedJobs, observerKey))
        {
            // A job that can never resume blocks the work, or may still do so after a failed delete, so nothing is started until a later lookup lists none. The caller re-arms its own retry.
            return JobId.NotSet;
        }

        // The observer may have moved on while the jobs were looked up. Nothing is awaited between this and the resume or start.
        if (CanStart?.Invoke() == false)
        {
            return JobId.NotSet;
        }

        var pausedJob = pausedJobs.FirstOrDefault();
        return pausedJob is not null ? await ResumeJob(pausedJob, observerKey) : await StartNewJob(request);
    }

    ImmutableList<JobState> SelectJobsOfTheObserver(IImmutableList<JobState> jobs, TRequest request) =>
        jobs.Where(job =>
            job.Request is TRequest observerRequest &&
            observerRequest.ObserverKey == request.ObserverKey &&
            RequestPredicate(observerRequest) &&
            !(ConcludedJobs?.Contains(job.Id) ?? false)).ToImmutableList();

    /// <summary>
    /// Deletes jobs stuck in preparation without any step - neither live nor resumable, they would block the work forever.
    /// </summary>
    /// <param name="jobs">The jobs to look through.</param>
    /// <param name="now">The current time.</param>
    /// <param name="observerKey">The observer whose jobs are being looked up.</param>
    /// <returns>The jobs that remain.</returns>
    async Task<IImmutableList<JobState>> DeleteAbandonedJobs(IImmutableList<JobState> jobs, DateTimeOffset now, ObserverKey observerKey)
    {
        var abandoned = jobs.Where(job => JobLiveness.PreparationAbandoned(job, now)).ToList();
        foreach (var job in abandoned)
        {
            Logger.DeletingAbandonedPreparingJob(job.Id, job.Type, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId);
            await JobsManager.Delete(job.Id);
        }

        return jobs.RemoveRange(abandoned);
    }

    async Task<JobId> ReportRunningJob(JobState runningJob, ObserverKey observerKey)
    {
        Logger.FoundRunningJob(runningJob.Id, runningJob.Type, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId);
        await OnAlreadyRunningJob();
        if (RestoreRunningJob is not null) await RestoreRunningJob(runningJob);
        return runningJob.Id;
    }

    bool IsResumable(JobState job) => job.Status == JobStatus.Stopped && !(IsObsolete?.Invoke((TRequest)job.Request) ?? false);

    async Task<JobId> ResumeJob(JobState pausedJob, ObserverKey observerKey)
    {
        Logger.FoundStoppedJob(pausedJob.Id, pausedJob.Type, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId);
        await OnResume();
        if (KnownJobs is not null && CanStart?.Invoke() == false) return JobId.NotSet;

        // Resuming can refuse - the observer is no longer subscribed, the job was never prepared. Reporting
        // the job's id anyway told the caller something is driving catch-up forward when nothing is: the job
        // stays Stopped, never finalizes, and never reports back. The observer is then left preparing catch-up
        // until the watchdog quarantines it, and every retry finds the same stopped job and refuses again.
        OnJobStartAttempt?.Invoke(pausedJob.Id);
        if (await JobsManager.Resume(pausedJob.Id))
        {
            return pausedJob.Id;
        }

        Logger.CouldNotResumeJob(pausedJob.Id, pausedJob.Type, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId);
        await OnResumeRefused();
        if (KnownJobs is null)
        {
            await RemoveRefusedJobThatNeverPrepared(pausedJob, observerKey);
        }
        return JobId.NotSet;
    }

    async Task<JobId> StartNewJob(TRequest request)
    {
        var jobTypes = JobTypes.Instance;
        var jobType = jobTypes is not null && jobTypes.GetFor(typeof(TJob)).TryGetResult(out var registeredType)
            ? registeredType
            : (JobType)typeof(TJob);
        var observerKey = request.ObserverKey;
        Logger.NeedToStartJob(jobType, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId);
        await OnStartNew();
        if (StampBeforeStart is not null)
        {
            request = await StampBeforeStart(request);

            // Storing the stamp was awaited, so the observer may have moved on since the last check.
            if (CanStart?.Invoke() == false) return JobId.NotSet;
        }

        OnJobStartAttempt?.Invoke(JobId.NotSet);
        var startResult = await JobsManager.Start<TJob, TRequest>(request);
        if (startResult is not null && startResult.TryGetResult(out var jobId))
        {
            return jobId;
        }

        // Starting can legitimately fail - e.g. a node joining a cluster where another node is
        // already handling the same observer job. The observer's watchdog retries later, so
        // failing to start must not take the caller (potentially silo startup) down.
        var error = startResult is not null && startResult.TryGetError(out var startError) ? startError : default;
        observerKey = request.ObserverKey;
        Logger.CouldNotStartJob(jobType, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId, error);
        return JobId.NotSet;
    }

    /// <summary>
    /// Removes a stopped job whose resume was refused when it was stopped before it prepared any step.
    /// </summary>
    /// <param name="refusedJob">The job that refused to resume.</param>
    /// <param name="observerKey">The observer whose job was refused.</param>
    /// <remarks>
    /// Such a job has nothing to resume and never will, so every later lookup would find it, refuse it again and leave the
    /// observer retrying catch-up in a tight loop. It carries no work: removing it lets the next catch-up start a job of its
    /// own. A caller that reports drops owns a per-turn budget of them, and this removal takes from that budget like any
    /// other drop, so a turn never deletes more than it allows; the job is then removed by a later turn instead.
    /// </remarks>
    async Task RemoveRefusedJobThatNeverPrepared(JobState refusedJob, ObserverKey observerKey)
    {
        var budgetAllowsRemoval = OnJobsDropped is null || MaxJobsToDrop > 0;
        if (!JobLiveness.NeverPrepared(refusedJob) || !budgetAllowsRemoval)
        {
            return;
        }

        Logger.RemovingUnresumableJob(refusedJob.Id, refusedJob.Type, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId);
        await JobsManager.Delete(refusedJob.Id);
        OnJobsDropped?.Invoke(1);
    }

    /// <summary>
    /// Deletes up to the allowed number of stopped jobs that were never prepared.
    /// </summary>
    /// <param name="pausedJobs">The stopped jobs.</param>
    /// <param name="observerKey">The observer whose jobs may be dropped.</param>
    /// <returns>True if there was no job that can never resume, so the work can go on; false if any was found, whether or not it could be deleted.</returns>
    /// <remarks>
    /// Deleting returns normally even when the job could not be removed, and a lookup that fails reports an empty listing, so
    /// a deletion is never taken as proof. Once a job has been dropped the caller starts nothing; its next retry looks the
    /// jobs up afresh and goes on only when no such job is listed.
    /// </remarks>
    async Task<bool> TryDropJobsThatCanNeverResume(List<JobState> pausedJobs, ObserverKey observerKey)
    {
        var unresumableJobs = pausedJobs.Where(job => !job.WasEverPrepared()).ToList();
        if (unresumableJobs.Count == 0)
        {
            return true;
        }

        var dropped = 0;
        foreach (var jobToDrop in unresumableJobs.Take(MaxJobsToDrop))
        {
            if (!await TryDrop(jobToDrop, observerKey))
            {
                break;
            }

            dropped++;
        }

        OnJobsDropped?.Invoke(dropped);
        return false;
    }

    async Task<bool> TryDrop(JobState jobToDrop, ObserverKey observerKey)
    {
        try
        {
            Logger.DroppingJobThatCanNeverResume(jobToDrop.Id, jobToDrop.Type, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId);
            await JobsManager.Delete(jobToDrop.Id);
            return true;
        }
        catch (Exception ex)
        {
            Logger.CouldNotDropJob(jobToDrop.Id, jobToDrop.Type, observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace, observerKey.EventSequenceId, ex);
            return false;
        }
    }
}
