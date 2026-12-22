// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Jobs;

/// <summary>
/// Helper methods for working with jobs for integration testing purposes.
/// </summary>
/// <remarks>
/// These are useful for integration tests where you want to ensure that a job has reached a certain state.
/// </remarks>>
public static class JobsWaitHelpers
{
    const int DefaultDelay = 50;

    /// <summary>
    /// Waits for there to be jobs in the system.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>Awaitable task.</returns>
    public static async Task<IEnumerable<Job>> WaitForThereToBeJobs(this IJobs jobs, TimeSpan? timeout = default)
    {
        using var timing = IntegrationTimings.BeginCurrent("sdk-jobs-present");
        timing?.Failure();
        timeout ??= TimeSpanFactory.DefaultTimeout();
        using var cts = new CancellationTokenSource(timeout.Value);
        while (true)
        {
            timing?.Poll();
            var currentJobs = await jobs.GetJobs();
            if (currentJobs.Any())
            {
                timing?.Success();
                return currentJobs;
            }

            await Task.Delay(DefaultDelay, cts.Token);
        }
    }

    /// <summary>
    /// Looks for jobs whose type contains the specified substring, returning what is there when the wait runs out.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="typeSubstring">Substring to match against <see cref="Job.Type"/>.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>The matching jobs, or none when the wait ran out.</returns>
    /// <remarks>
    /// A job is a transient artifact - it is removed when it completes - so short work can finish before the
    /// first poll looks for it. Use this where a job carries information worth having when it is still there,
    /// such as why a replay failed, but where its absence is not itself the failure. Where the job must exist,
    /// use <see cref="WaitForThereToBeJobOfType"/>, which fails when it does not appear.
    /// </remarks>
    public static async Task<IEnumerable<Job>> TryFindJobsOfType(this IJobs jobs, string typeSubstring, TimeSpan? timeout = default)
    {
        using var timing = IntegrationTimings.BeginCurrent("sdk-jobs-try-find");
        timing?.Failure();
        timeout ??= TimeSpanFactory.DefaultTimeout();
        var deadline = DateTimeOffset.UtcNow + timeout.Value;
        while (DateTimeOffset.UtcNow < deadline)
        {
            timing?.Poll();
            var currentJobs = await jobs.GetJobs();
            var matching = currentJobs.Where(job => job.Type.Value.Contains(typeSubstring, StringComparison.Ordinal)).ToArray();
            if (matching.Length != 0)
            {
                timing?.Success();
                return matching;
            }

            await Task.Delay(DefaultDelay);
        }

        timing?.Success();
        return [];
    }

    /// <summary>
    /// Waits for a job whose type contains the specified substring.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="typeSubstring">Substring to match against <see cref="Job.Type"/>.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>The matching jobs.</returns>
    public static async Task<IEnumerable<Job>> WaitForThereToBeJobOfType(this IJobs jobs, string typeSubstring, TimeSpan? timeout = default)
    {
        using var timing = IntegrationTimings.BeginCurrent("sdk-jobs-of-type");
        timing?.Failure();
        timeout ??= TimeSpanFactory.DefaultTimeout();
        var matching = Enumerable.Empty<Job>();
        using var cts = new CancellationTokenSource(timeout.Value);
        while (!matching.Any())
        {
            timing?.Poll();
            var currentJobs = await jobs.GetJobs();
            matching = currentJobs.Where(j => j.Type.Value.Contains(typeSubstring, StringComparison.Ordinal));
            if (!matching.Any())
            {
                await Task.Delay(DefaultDelay, cts.Token);
            }
        }

        timing?.Success();
        return matching;
    }

    /// <summary>
    /// Waits for there to be no jobs in the system.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <param name="includeStatuses">Job statuses allowed to remain. By default, no jobs may remain.</param>
    /// <returns>Awaitable task.</returns>
    public static Task<IEnumerable<Job>> WaitForThereToBeNoJobs(this IJobs jobs, TimeSpan? timeout = default, params JobStatus[] includeStatuses) =>
        WaitForDrain(jobs, timeout, includeStatuses, failOnTerminalFailure: false);

    /// <summary>
    /// Waits for all jobs to drain, failing immediately if any observed job has failed.
    /// </summary>
    /// <remarks>
    /// A job kept after completing successfully, such as a constraint reindex, counts as drained.
    /// </remarks>
    /// <param name="jobs">The jobs system.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="JobFailedWhileWaiting">A poll observed a terminal job failure.</exception>
    public static Task WaitForJobsToDrainSuccessfully(this IJobs jobs, TimeSpan? timeout = default) =>
        WaitForDrain(jobs, timeout, [JobStatus.CompletedSuccessfully], failOnTerminalFailure: true);

    /// <summary>
    /// Waits for a job to be completed.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="jobId">Job ID.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>Awaitable task.</returns>
    public static Task<Job> WaitTillJobProgressCompleted(this IJobs jobs, JobId jobId, TimeSpan? timeout = null) =>
        jobs.WaitTillJobMeetsPredicate(jobId, state => state.Progress.IsCompleted, timeout);

    /// <summary>
    /// Waits for a job to be stopped.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="jobId">Job ID.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>Awaitable task.</returns>
    public static Task<Job> WaitTillJobProgressStopped(this IJobs jobs, JobId jobId, TimeSpan? timeout = null) =>
        jobs.WaitTillJobMeetsPredicate(jobId, state => state.Progress.IsStopped, timeout);

    /// <summary>
    /// Waits for a job to reach a terminal state or to no longer exist.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="jobId">Job ID.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>
    /// The final <see cref="Job"/> state when it is retained; otherwise <see langword="null"/>
    /// if the job has been removed after completion or deletion.
    /// </returns>
    public static async Task<Job?> WaitTillJobCompletesOrIsDeleted(this IJobs jobs, JobId jobId, TimeSpan? timeout = null)
    {
        using var timing = IntegrationTimings.BeginCurrent("sdk-job-terminal-or-deleted");
        timing?.Failure();
        timeout ??= TimeSpanFactory.DefaultTimeout();
        using var cts = new CancellationTokenSource(timeout.Value);
        while (true)
        {
            timing?.Poll();
            var currentJob = await jobs.GetJob(jobId);
            if (currentJob is null)
            {
                timing?.Success();
                return null;
            }

            if (currentJob.Status is JobStatus.CompletedSuccessfully or JobStatus.CompletedWithFailures or JobStatus.Failed)
            {
                timing?.Success();
                return currentJob;
            }

            await Task.Delay(DefaultDelay, cts.Token);
        }
    }

    /// <summary>
    /// Waits for a job to be deleted.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="jobId">Job ID.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>Awaitable task.</returns>
    public static async Task WaitTillJobIsDeleted(this IJobs jobs, JobId jobId, TimeSpan? timeout = null)
    {
        using var timing = IntegrationTimings.BeginCurrent("sdk-job-deleted");
        timing?.Failure();
        timeout ??= TimeSpanFactory.DefaultTimeout();
        using var cts = new CancellationTokenSource(timeout.Value);
        while (true)
        {
            timing?.Poll();
            var currentJobs = await jobs.GetJobs();
            if (!currentJobs.Any(_ => _.Id == jobId))
            {
                timing?.Success();
                return;
            }

            await Task.Delay(DefaultDelay, cts.Token);
        }
    }

    /// <summary>
    /// Waits for a job to reach a certain state based on a predicate.
    /// </summary>
    /// <param name="jobs"><see cref="IJobs"/> system.</param>
    /// <param name="jobId">Job ID.</param>
    /// <param name="predicate">Predicate to check the job state.</param>
    /// <param name="timeout">Optional timeout. Defaults to 5 seconds.</param>
    /// <returns>Awaitable task.</returns>
    public static async Task<Job> WaitTillJobMeetsPredicate(this IJobs jobs, JobId jobId, Func<Job, bool> predicate, TimeSpan? timeout = null)
    {
        using var timing = IntegrationTimings.BeginCurrent("sdk-job-predicate");
        timing?.Failure();
        timeout ??= TimeSpanFactory.DefaultTimeout();
        using var cts = new CancellationTokenSource(timeout.Value);
        while (true)
        {
            timing?.Poll();
            var currentJob = await jobs.GetJob(jobId);
            if (currentJob is not null && predicate(currentJob))
            {
                timing?.Success();
                return currentJob;
            }

            await Task.Delay(DefaultDelay, cts.Token);
        }
    }

    static async Task<IEnumerable<Job>> WaitForDrain(IJobs jobs, TimeSpan? timeout, JobStatus[] includeStatuses, bool failOnTerminalFailure)
    {
        using var timing = IntegrationTimings.BeginCurrent("sdk-jobs-empty");
        timing?.Failure();
        timeout ??= TimeSpanFactory.DefaultTimeout();
        using var cts = new CancellationTokenSource(timeout.Value);
        while (true)
        {
            timing?.Poll();
            var currentJobs = (await jobs.GetJobs()).ToArray();
            if (failOnTerminalFailure && Array.Find(currentJobs, _ => _.Status is JobStatus.Failed or JobStatus.CompletedWithFailures) is { } failed)
            {
                throw new JobFailedWhileWaiting(failed);
            }

            if (currentJobs.All(_ => includeStatuses.Contains(_.Status)))
            {
                timing?.Success();
                return currentJobs;
            }

            await Task.Delay(DefaultDelay, cts.Token);
        }
    }
}
