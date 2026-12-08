// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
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
    /// Starts a constraint reindex unless an outstanding job covers the requested constraints on the same event sequence.
    /// </summary>
    /// <param name="jobsManager">The jobs manager for the namespace.</param>
    /// <param name="request">The constraint reindex request.</param>
    /// <returns>The reused or newly started job identifier, or the reason the job could not be started.</returns>
    /// <remarks>
    /// With two concurrent rebuilds of one constraint, the first to finish reopens appends while the second is still rebuilding.
    /// Only outstanding jobs are reused: a finished job may predate this kernel.
    /// </remarks>
    public static async Task<Result<JobId, StartJobError>> StartReindexUnlessCovered(this IJobsManager jobsManager, ReindexConstraintsRequest request)
    {
        var requestedNames = request.Changes.Select(_ => _.Name);
        var jobs = await jobsManager.GetOutstandingJobsOf<IReindexConstraints>();
        foreach (var job in jobs)
        {
            if (job.Request is not ReindexConstraintsRequest outstanding || outstanding.EventSequenceId != request.EventSequenceId)
            {
                continue;
            }

            if (outstanding.Changes.Select(_ => _.Name).ToHashSet().IsSupersetOf(requestedNames))
            {
                return job.Id;
            }
        }

        return await jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(request);
    }
}
