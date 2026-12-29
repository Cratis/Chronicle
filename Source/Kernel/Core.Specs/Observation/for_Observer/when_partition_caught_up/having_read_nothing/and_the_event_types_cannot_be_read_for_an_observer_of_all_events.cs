// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

public class and_the_event_types_cannot_be_read_for_an_observer_of_all_events : given.an_observer_of_all_events_with_one_partition_being_caught_up
{
    void Establish()
    {
        GivenNextEventOfAnyType(43UL);
        _eventTypesStorage.GetLatestForAllEventTypes()
            .Returns(Task.FromException<IEnumerable<EventTypeSchema>>(new InvalidOperationException("Storage is unavailable")));
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, _lastHandledEventSequenceNumber);

    [Fact] void should_not_start_another_catch_up() => CheckDidNotStartCatchupJob();
    [Fact] void should_fail_the_partition() => _failedPartitionsState.Partitions.Single().Partition.ShouldEqual(_partition);
}
