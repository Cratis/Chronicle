// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_same_event_is_delivered_twice : given.an_observer_with_subscription_for_specific_event_type
{
    readonly List<AppendedEvent> _handledEvents = [];

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            NextEventSequenceNumber = 42UL,
            LastHandledEventSequenceNumber = 41UL
        };

        _subscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(callInfo =>
            {
                var events = callInfo.Arg<IEnumerable<AppendedEvent>>();
                _handledEvents.AddRange(events);
                return ObserverSubscriberResult.Ok(events.Last().Context.SequenceNumber);
            });
    }

    async Task Because() => await _observer.Handle(
        "Something",
        [
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL),
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL),
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL),
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)
        ]);

    [Fact] void should_forward_each_event_once() => _handledEvents.Select(@event => @event.Context.SequenceNumber).ShouldEqual<EventSequenceNumber>(42UL, 43UL);
    [Fact] void should_continue_after_the_last_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)44UL);
}
