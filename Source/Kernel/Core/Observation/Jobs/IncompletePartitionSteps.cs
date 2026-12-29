// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Reads from the stored steps of a job which partitions it left incomplete, and where.
/// </summary>
internal static class IncompletePartitionSteps
{
    /// <summary>
    /// Lists the partition steps that did not complete.
    /// </summary>
    /// <param name="steps">The storage of the steps.</param>
    /// <param name="jobId">The job that ran them.</param>
    /// <returns>The steps.</returns>
    internal static async Task<IReadOnlyList<JobStepState>> List(IJobStepStorage steps, JobId jobId)
    {
        var listed = await steps.GetForJob(
            jobId,
            JobStepStatus.Unknown,
            JobStepStatus.Scheduled,
            JobStepStatus.Running,
            JobStepStatus.CompletedWithFailure,
            JobStepStatus.Stopped,
            JobStepStatus.Failed,
            JobStepStatus.Unreachable,
            JobStepStatus.Removing);
        listed.RethrowError();
        return listed.GetResult().Where(step => step is not HandleEventsForObserverState &&
            (step.GetType() != typeof(JobStepState) || Type.GetType(step.Type.Value) != typeof(IHandleEventsForObserver))).ToArray();
    }

    /// <summary>
    /// Reads the partition of a step and how far the step got.
    /// </summary>
    /// <param name="steps">The storage of the steps.</param>
    /// <param name="jobId">The job that ran the step.</param>
    /// <param name="step">The listed step.</param>
    /// <param name="progress">What the steps reported, which can be ahead of what they stored.</param>
    /// <returns>The incomplete partition.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the step does not tell its partition or start position.</exception>
    internal static async Task<IncompletePartition> Read(IJobStepStorage steps, JobId jobId, JobStepState step, IReadOnlyDictionary<JobStepId, EventSequenceNumber> progress)
    {
        var stepId = step.Id.JobStepId;
        if (step is not HandleEventsForPartitionState partition)
        {
            // SQL returns base states from the list, but a typed Read restores the partition and its progress.
            var read = await steps.Read<HandleEventsForPartitionState>(jobId, stepId);
            read.RethrowError();
            if (!read.TryGetResult(out partition))
            {
                throw new InvalidOperationException($"Could not read the incomplete step {stepId}.");
            }
        }

        if (partition.Partition?.Value is null || !partition.StartEventSequenceNumber.IsActualValue)
        {
            throw new InvalidOperationException($"The incomplete step {stepId} does not identify its partition and start position.");
        }

        var lastHandled = progress.GetValueOrDefault(stepId, partition.LastSuccessfullyHandledEventSequenceNumber);
        return new(partition.Partition, lastHandled, partition.StartEventSequenceNumber);
    }
}
