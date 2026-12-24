// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

public class and_a_registered_event_follows_for_an_observer_of_all_events : given.an_observer_of_all_events_with_one_partition_being_caught_up
{
    void Establish()
    {
        GivenNextEventOfAnyType(43UL);
        GivenNextEventOfARegisteredType(43UL);
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, _lastHandledEventSequenceNumber);

    [Fact] void should_start_another_catch_up() => CheckStartedCatchupJob(_lastHandledEventSequenceNumber);
    [Fact] void should_not_reload_the_event_types() => _eventTypesStorage.DidNotReceive().Invalidate(Arg.Any<EventTypeId>());
}
