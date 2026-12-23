// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_missing_row_and_a_registration_replaced_after_removal : given.a_subscriber_without_a_published_row
{
    void Establish()
    {
        _history.Commit(_definition with { EventTypes = [new EventType("event-type-2", 1)] });
        _history.Commit(_definition.Identifier, new EventStoreSubscriptionRemoved());
        _history.Commit(_definition);
        _events = [_events[0], CreateEvent(43UL, "event-type-2")];
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_only_one_event() => AppendCalls().ShouldEqual(1);
    [Fact] void should_forward_the_event_of_the_live_registration() => ForwardedType().ShouldEqual(new EventType("event-type-1", 1));
    [Fact] void should_move_past_the_event_of_the_removed_registration() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)43UL);
}
