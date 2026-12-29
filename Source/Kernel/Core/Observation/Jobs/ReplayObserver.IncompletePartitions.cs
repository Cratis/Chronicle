// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Stores which partitions a reactor's replay left incomplete, so the observer can continue each of them as a replay.
/// </content>
public partial class ReplayObserver
{
    /// <summary>
    /// The number of incomplete partitions the observer continues one by one. With more, the whole replay runs again.
    /// </summary>
    /// <remarks>
    /// Each of them is held in the observer's state, which is written once more for every one that ends.
    /// </remarks>
    internal const int MaximumIncompletePartitions = 1_000;

    readonly Dictionary<JobStepId, EventSequenceNumber> _incompleteStepProgress = [];

    /// <inheritdoc/>
    // The observer reads the list after this job has completed, and the partitions it continues read their range here.
    protected override bool KeepAfterCompleted => State.IncompletePartitions is { Count: > 0 };

    void RecordIncompleteProgress(JobStepId stepId, JobStepResult result)
    {
        if (result.TryGetError(out _) &&
            HandleEventsStepResults.ReadProgress(result, jsonSerializerOptions) is { LastHandledEventSequenceNumber.IsActualValue: true } progress)
        {
            _incompleteStepProgress[stepId] = progress.LastHandledEventSequenceNumber;
        }
        else
        {
            _incompleteStepProgress.Remove(stepId);
        }
    }

    async Task StoreIncompletePartitions()
    {
        if (AllStepsCompletedSuccessfully || Request.ObserverType != ObserverType.Reactor || State.ReplayedInOneSweep)
        {
            return;
        }

        if (!State.ReplayEndSequenceNumber.IsActualValue)
        {
            // The steps had no fixed end beside a silo of an earlier release. Without any handled event either, the observer
            // starts over from the first event.
            State.ReplayEndSequenceNumber = State.LastHandledEventSequenceNumber;
            if (!State.ReplayEndSequenceNumber.IsActualValue) return;
        }

        var steps = storage.GetEventStore(JobKey.Scope).GetNamespace(JobKey.Namespace).JobSteps;
        var listed = await IncompletePartitionSteps.List(steps, JobId);

        // A silo of an earlier release can not continue them, and the observer can run on one.
        var canBeContinued = ContinuedReplaysFloor.IsReached(clusterReleases);
        State.IncompletePartitionsOverflowed = listed.Count > (canBeContinued ? MaximumIncompletePartitions : 0);
        State.IncompletePartitions = null;
        if (!State.IncompletePartitionsOverflowed)
        {
            var incomplete = new List<IncompletePartition>(listed.Count);
            foreach (var step in listed)
            {
                incomplete.Add(await IncompletePartitionSteps.Read(steps, JobId, step, _incompleteStepProgress));
            }

            State.IncompletePartitions = incomplete;
        }

        if ((await WriteState()).TryGetException(out var exception)) throw exception;
        if (State.IncompletePartitionsOverflowed)
        {
            if (canBeContinued) logger.ReplayIncompletePartitionLimitExceeded(Request.ObserverKey, listed.Count);
            else logger.ReplayCanNotBeContinuedBesideEarlierRelease(Request.ObserverKey, listed.Count);
            throw canBeContinued
                ? ReplayCouldNotBeEnded.TooManyIncompletePartitions(listed.Count)
                : ReplayCouldNotBeEnded.EarlierReleaseCanNotContinue(listed.Count);
        }
    }
}
