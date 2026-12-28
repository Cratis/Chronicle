// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_verifying_live_start;

/// <summary>
/// The event sequence stores an event and its silo is lost before the event is handed over. The queues survive, and the event
/// sequence that takes over hands them the next event.
/// </summary>
public class and_a_stored_event_was_never_handed_over_after_a_verified_start : given.a_queue_behind_its_coordinator
{
    async Task Because()
    {
        await HandOver(MatchingAt(105));
        _history = [MatchingAt(106)];
        ObserverIsAt(106);
        await HandOver(MatchingAt(107));
    }

    [Fact] void should_not_deliver_past_the_missing_event() => _handledEvents.ShouldEqual(1);
    [Fact] void should_request_catch_up() => _observer.Received(1).CatchUp();
}
