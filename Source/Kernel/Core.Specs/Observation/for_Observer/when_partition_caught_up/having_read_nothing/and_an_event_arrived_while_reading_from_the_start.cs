// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

public class and_an_event_arrived_while_reading_from_the_start : given.an_observer_with_one_partition_being_caught_up
{
    void Establish() => _eventSequence
        .GetNextSequenceNumberGreaterOrEqualTo(EventSequenceNumber.First, Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
        .Returns((EventSequenceNumber)5UL);

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);

    [Fact] void should_catch_up_from_the_start() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(request => request.FromSequenceNumber == EventSequenceNumber.First));
}
