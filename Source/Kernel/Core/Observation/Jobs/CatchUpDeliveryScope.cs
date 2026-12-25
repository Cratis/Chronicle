// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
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
        var partitions = new List<Key>();
        foreach (var step in await UnfinishedSteps(storage, job))
        {
            // SQL lists base states, but retains the grain interface and the concrete state for a typed read.
            var storedType = step.GetType() == typeof(JobStepState) ? Type.GetType(step.Type.Value) : null;
            if (step is HandleEventsForObserverState || storedType == typeof(IHandleEventsForObserver))
            {
                return new([], true);
            }

            var key = await ReadPartition(storage, job, step, storedType);
            if (key?.Value is null)
            {
                throw new InvalidOperationException("Catch-up could not restore the delivery scope of a prepared step.");
            }

            partitions.Add(key);
        }

        return new(partitions, false);
    }

    /// <summary>
    /// Reads the delivery scope from the list of steps alone, with one read however many steps the job has.
    /// </summary>
    /// <param name="storage">The storage for the job's steps.</param>
    /// <param name="job">The catch-up job.</param>
    /// <returns>The delivery scope; every partition when the list does not say which partition a step delivers to.</returns>
    /// <remarks>
    /// SQL lists base states without the partition, and reading each of them is too much for a check that is repeated.
    /// </remarks>
    internal static async Task<CatchUpDeliveryScope> ReadFromList(IJobStepStorage storage, JobId job)
    {
        var steps = await UnfinishedSteps(storage, job);
        var partitions = steps.Select(_ => (_ as HandleEventsForPartitionState)?.Partition).Where(_ => _?.Value is not null).Select(_ => _!).ToArray();
        return partitions.Length == steps.Count ? new(partitions, false) : new([], true);
    }

    static async Task<IImmutableList<JobStepState>> UnfinishedSteps(IJobStepStorage storage, JobId job)
    {
        var result = await storage.GetForJob(job, JobStepStatus.Unknown, JobStepStatus.Scheduled, JobStepStatus.Running, JobStepStatus.Stopped, JobStepStatus.Removing);
        result.RethrowError();
        return result.GetResult();
    }

    static async Task<Key?> ReadPartition(IJobStepStorage storage, JobId job, JobStepState step, Type? storedType)
    {
        if (step is HandleEventsForPartitionState partition)
        {
            return partition.Partition;
        }

        if (storedType != typeof(IHandleEventsForPartition))
        {
            return null;
        }

        var persisted = await storage.Read<HandleEventsForPartitionState>(job, step.Id.JobStepId);
        persisted.RethrowError();
        return persisted.IsSuccess ? persisted.GetResult().Partition : null;
    }
}
