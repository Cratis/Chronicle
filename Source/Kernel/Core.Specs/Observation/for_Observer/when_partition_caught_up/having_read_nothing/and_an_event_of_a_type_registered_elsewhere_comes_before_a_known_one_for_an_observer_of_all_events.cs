// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.having_read_nothing;

/// <summary>
/// The catch-up reads with the event types held on the silo. Started with a list that misses the type of the first event, it
/// would read only the known event after it and pass over the first one for good.
/// </summary>
public class and_an_event_of_a_type_registered_elsewhere_comes_before_a_known_one_for_an_observer_of_all_events : given.an_observer_of_all_events_with_one_partition_being_caught_up
{
    static readonly EventType _typeKnownHere = new("type-known-here", EventTypeGeneration.First);

    void Establish()
    {
        var registered = _eventTypesStorage.GetLatestForAllEventTypes().GetAwaiter().GetResult();
        _eventTypesStorage.GetLatestForAllEventTypes()
            .Returns([new EventTypeSchema(_typeKnownHere, EventTypeOwner.Client, EventTypeSource.Code, new JsonSchema())]);
        _eventTypesStorage
            .When(_ => _.Invalidate(Arg.Any<EventTypeId>()))
            .Do(_ => _eventTypesStorage.GetLatestForAllEventTypes().Returns(registered));
        GivenNextEventOfAnyType(43UL);
        GivenNextEventOfARegisteredType(43UL);
        _eventSequence
            .GetNextSequenceNumberGreaterOrEqualTo(_lastHandledEventSequenceNumber.Next(), Arg.Is<IEnumerable<EventType>>(types => types.SequenceEqual(new[] { _typeKnownHere })), Arg.Any<EventSourceId>())
            .Returns((EventSequenceNumber)44UL);
    }

    async Task Because() => await _observer.PartitionCaughtUp(_partition, EventSequenceNumber.Unavailable, _lastHandledEventSequenceNumber);

    [Fact] void should_reload_the_event_types() => _eventTypesStorage.Received(1).Invalidate(Arg.Any<EventTypeId>());
    [Fact] void should_start_another_catch_up() => CheckStartedCatchupJob(_lastHandledEventSequenceNumber);
}
