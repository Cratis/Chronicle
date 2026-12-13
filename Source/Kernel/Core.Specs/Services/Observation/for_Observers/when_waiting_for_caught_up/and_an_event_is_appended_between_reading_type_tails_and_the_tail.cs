// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_caught_up;

public class and_an_event_is_appended_between_reading_type_tails_and_the_tail : given.a_log_with_event_type_tails
{
    WaitForObserverCompletionResponse _result;
    bool _typeTailsRead;

    void Establish()
    {
        AddObserver("projection-a", 50, Concepts.Observation.ObserverType.Projection, "a-recorded");

        // The sequence tail only moves past the type tail once the type tails have been read, as when an append lands in between.
        _eventSequenceStorage.GetTailSequenceNumbersForEventTypes(Arg.Any<IEnumerable<EventType>>()).Returns(callInfo =>
        {
            _typeTailsRead = true;
            IImmutableDictionary<EventType, EventSequenceNumber> result = callInfo.Arg<IEnumerable<EventType>>()
                .ToImmutableDictionary(_ => _, _ => (EventSequenceNumber)90UL);
            return Task.FromResult(result);
        });
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>>())
            .Returns(_ => Task.FromResult((EventSequenceNumber)(_typeTailsRead ? 101UL : 80UL)));
    }

    async Task Because() => _result = await _observers.WaitForCaughtUp(new WaitForObserversCaughtUpRequest
    {
        EventStore = "event-store",
        Namespace = "event-store-namespace",
        EventSequenceId = EventSequenceId.Log,
        ObserverIds = ["projection-a"],
        TimeoutMilliseconds = 1
    });

    [Fact] void should_still_await_the_events_before_the_append() => _result.OutstandingObservers.ShouldContainOnly("projection-a");
    [Fact] void should_not_be_caught_up() => _result.IsSuccess.ShouldBeFalse();
}
