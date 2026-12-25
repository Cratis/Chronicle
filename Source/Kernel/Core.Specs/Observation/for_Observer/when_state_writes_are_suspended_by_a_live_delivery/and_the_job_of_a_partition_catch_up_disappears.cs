// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_state_writes_are_suspended_by_a_live_delivery;

public class and_the_job_of_a_partition_catch_up_disappears : given.a_live_delivery_that_has_not_finished
{
    static readonly Key _widePartition = "wide-registration";
    readonly JobId _wideJob = JobId.New();

    void Establish() => _eventSequence
        .GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)Partition)
        .Returns(FirstEvent);

    async Task Because()
    {
        await WhileDelivering(async () =>
        {
            await _observer.RegisterCatchingUpPartitions(_wideJob, null, [_widePartition]);
            await _observer.PartitionCaughtUp(Partition, 20UL);
        });

        // No job is listed for the partition, so its catch-up has disappeared before routing could see it.
        await _observer.CaughtUp(_wideJob, 150UL, 150UL);
    }

    [Fact] void should_start_the_partition_catch_up_without_an_epoch() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == Partition && _.OwnershipEpoch == null));
    [Fact] void should_release_the_wide_registration() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_widePartition);
    [Fact] void should_keep_the_partition_hold() => _stateStorage.State.CatchingUpPartitions.ShouldContain(Partition);
}
