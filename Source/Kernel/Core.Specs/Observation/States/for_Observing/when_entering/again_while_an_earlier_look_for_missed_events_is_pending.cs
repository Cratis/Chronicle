// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.States.for_Observing.when_entering;

public class again_while_an_earlier_look_for_missed_events_is_pending : given.an_observing_state
{
    readonly TaskCompletionSource<EventSequenceNumber> _earlierTail = new();

    void Establish()
    {
        _storedState = _storedState with { NextEventSequenceNumber = 5UL };
        _eventSequence.GetTailSequenceNumber().Returns(_earlierTail.Task, Task.FromResult<EventSequenceNumber>(10));
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(Task.FromResult(Result<EventSequenceNumber, GetSequenceNumberError>.Success((EventSequenceNumber)5)));
    }

    async Task Because()
    {
        var earlier = _state.HasMissedEvents(_storedState, _subscription);
        await _state.OnLeave(_storedState);
        await _state.OnEnter(_storedState);

        // The earlier look read the tail before the missed event was appended.
        _earlierTail.SetResult(4UL);
        await earlier;
    }

    [Fact] void should_still_owe_the_check_for_the_event_the_new_entry_found() => _state.MissedEventsCheckOwed.ShouldBeTrue();
    [Fact] void should_still_need_the_routing_the_new_entry_asked_for() => _state.RoutesAgain.ShouldBeTrue();
}
