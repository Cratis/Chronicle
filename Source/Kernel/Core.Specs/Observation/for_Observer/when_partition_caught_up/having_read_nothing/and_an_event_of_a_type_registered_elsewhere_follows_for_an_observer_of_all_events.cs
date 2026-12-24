// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

/// <summary>
/// Event types are cached per silo. A type registered on another silo can be missing from the cache, and its event must not
/// be taken for a redacted one.
/// </summary>
public class and_an_event_of_a_type_registered_elsewhere_follows_for_an_observer_of_all_events : given.an_observer_of_all_events_with_one_partition_being_caught_up
{
    void Establish()
    {
        var registered = _eventTypesStorage.GetLatestForAllEventTypes().GetAwaiter().GetResult();
        _eventTypesStorage.GetLatestForAllEventTypes().Returns([]);
        _eventTypesStorage
            .When(_ => _.Invalidate(Arg.Any<EventTypeId>()))
            .Do(_ => _eventTypesStorage.GetLatestForAllEventTypes().Returns(registered));
        GivenNextEventOfAnyType(43UL);
        GivenNextEventOfARegisteredType(43UL);
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, _lastHandledEventSequenceNumber);

    [Fact] void should_start_another_catch_up() => CheckStartedCatchupJob(_lastHandledEventSequenceNumber);
}
