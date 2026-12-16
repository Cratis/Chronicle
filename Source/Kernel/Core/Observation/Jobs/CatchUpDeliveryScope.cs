// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// The partitions a catch-up job can still deliver to, as prepared on its steps.
/// </summary>
/// <param name="Partitions">Keys for a partitioned catch-up.</param>
/// <param name="WalkingEveryPartition">Whether the job reads across partitions in one step.</param>
internal sealed record CatchUpDeliveryScope(IEnumerable<Key> Partitions, bool WalkingEveryPartition)
{
    /// <summary>
    /// Reads the delivery scope after preparation, when the durable step states carry the scope supplied to each step.
    /// </summary>
    /// <param name="storage">The storage for the job's steps.</param>
    /// <param name="job">The catch-up job.</param>
    /// <returns>The delivery scope of the steps that can still run.</returns>
    /// <exception cref="InvalidOperationException">A persisted step does not identify a catch-up delivery scope.</exception>
    internal static async Task<CatchUpDeliveryScope> Read(IJobStepStorage storage, JobId job)
    {
        var result = await storage.GetForJob(job, JobStepStatus.Unknown, JobStepStatus.Scheduled, JobStepStatus.Running, JobStepStatus.Stopped, JobStepStatus.Removing);
        result.RethrowError();
        var partitions = new List<Key>();
        foreach (var step in result.AsT0)
        {
            switch (step)
            {
                case HandleEventsForObserverState:
                    return new([], true);
                case HandleEventsForPartitionState partition:
                    partitions.Add(partition.Partition);
                    break;
                default:
                    throw new InvalidOperationException("Catch-up could not restore the delivery scope of a prepared step.");
            }
        }

        return new(partitions, false);
    }
}
