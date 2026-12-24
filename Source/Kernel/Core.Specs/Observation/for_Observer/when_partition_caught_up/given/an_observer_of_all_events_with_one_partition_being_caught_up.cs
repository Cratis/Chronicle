// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.given;

public class an_observer_of_all_events_with_one_partition_being_caught_up : an_observer_with_one_partition_being_caught_up
{
    protected static readonly EventType _registeredType = new("registered-type", EventTypeGeneration.First);

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { SubscribesToAllEvents = true };
        _eventTypesStorage.GetLatestForAllEventTypes()
            .Returns([new EventTypeSchema(_registeredType, EventTypeOwner.Client, EventTypeSource.Code, new JsonSchema())]);
    }

    protected void GivenNextEventOfAnyType(EventSequenceNumber next) => _eventSequence
        .GetNextSequenceNumberGreaterOrEqualTo(_lastHandledEventSequenceNumber.Next(), Arg.Is<IEnumerable<EventType>>(types => !types.Any()), Arg.Any<EventSourceId>())
        .Returns(next);

    protected void GivenNextEventOfARegisteredType(EventSequenceNumber next) => _eventSequence
        .GetNextSequenceNumberGreaterOrEqualTo(_lastHandledEventSequenceNumber.Next(), Arg.Is<IEnumerable<EventType>>(types => types.SequenceEqual(new[] { _registeredType })), Arg.Any<EventSourceId>())
        .Returns(next);
}
