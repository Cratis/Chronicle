// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Starts or reuses constraint reindex jobs for patches.
/// </summary>
public static class ConstraintReindexAdmission
{
    /// <summary>
    /// Starts a constraint reindex unless a job already covers the requested constraints on the same event sequence.
    /// </summary>
    /// <param name="jobsManager">The jobs manager for the namespace.</param>
    /// <param name="request">The constraint reindex request.</param>
    /// <returns>The reused or newly started job identifier, or the reason admission was refused.</returns>
    /// <remarks>
    /// With two concurrent rebuilds of one constraint, the first to finish reopens appends while the second is still rebuilding.
    /// A finished job may predate this kernel. A stopped or removing job cannot finish the reindex, but must not
    /// be resumed or replaced here because it may still be finalizing an earlier execution.
    /// </remarks>
    public static async Task<Result<JobId, string>> StartReindexUnlessCovered(this IJobsManager jobsManager, ReindexConstraintsRequest request)
    {
        var requestedNames = request.Changes.Select(_ => _.Name);
        var jobs = await jobsManager.GetOutstandingJobsOf<IReindexConstraints>();
        JobState? blockingJob = null;
        foreach (var job in jobs.Where(_ => CoversReindex(_, request.EventSequenceId, requestedNames)))
        {
            if (CanFinishReindex(job.Status))
            {
                return job.Id;
            }

            blockingJob ??= job;
        }

        if (blockingJob is not null)
        {
            return Result<JobId, string>.Failed($"Covering reindex job '{blockingJob.Id}' has status {blockingJob.Status}");
        }

        var started = await jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(request);
        return started.Match(Result<JobId, string>.Success, error => Result<JobId, string>.Failed(error.ToString()));
    }

    static bool CoversReindex(JobState job, EventSequenceId eventSequenceId, IEnumerable<ConstraintName> requestedNames)
    {
        if (job.Request is not ReindexConstraintsRequest outstanding || outstanding.EventSequenceId != eventSequenceId)
        {
            return false;
        }

        return outstanding.Changes.Select(_ => _.Name).ToHashSet().IsSupersetOf(requestedNames);
    }

    static bool CanFinishReindex(JobStatus status) => status is
        JobStatus.None or JobStatus.PreparingJob or JobStatus.PreparingSteps or JobStatus.StartingSteps or JobStatus.Running;
}
