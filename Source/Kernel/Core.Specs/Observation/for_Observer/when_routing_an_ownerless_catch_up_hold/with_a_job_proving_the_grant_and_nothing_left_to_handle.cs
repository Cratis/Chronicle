// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class with_a_job_proving_the_grant_and_nothing_left_to_handle : given.an_observer_with_a_stored_catch_up_hold
{
    async Task Establish()
    {
        await RestoreStoredHold(_grantPosition, _partition);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(EventSequenceNumber.Unavailable);
    }

    Task Because() => RouteAndSettle();

    [Fact] void should_release_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_record_a_failure() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeFalse();
    [Fact] void should_not_start_a_catch_up() =>
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
