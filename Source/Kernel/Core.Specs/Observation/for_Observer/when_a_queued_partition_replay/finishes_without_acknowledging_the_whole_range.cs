// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class finishes_without_acknowledging_the_whole_range : when_partition_replayed.given.an_observer_and_a_partition_replay_job
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_cover_the_request_without_clearing_an_older_failure_without_a_position(bool resumedFromCheckpoint)
    {
        var job = await StartReplay(wildcard: false, stepAlreadyCounted: true, queued: true);

        // A fresh client can acknowledge an earlier position; a resumed step cannot attest to its skipped prefix.
        var progress = new HandleEventsForPartitionResult(resumedFromCheckpoint ? 42UL : 41UL)
        {
            LastScannedEventSequenceNumber = 42UL,
            AllReadEventsAcknowledged = false,
            EventTypesRead = [_eventType],
            FiltersApplied = ObserverDurableSubscriptionFilters.From(ObserverFilters.None)
        };
        await job.RecordStepForTesting(JobStepId.New(), JobStepResult.Succeeded(progress));
        await job.CompleteForTesting();

        _stateStorage.State.PartitionRepairs.ShouldBeNull();
        PartitionIsFailed.ShouldBeTrue();
        PartitionIsHeld.ShouldBeFalse();

        await Reactivate();
        await Subscribe(filters: null);
        await _observer.RunWatchdogAsync();

        await _jobsManager.Received(2).Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>());
    }
}
