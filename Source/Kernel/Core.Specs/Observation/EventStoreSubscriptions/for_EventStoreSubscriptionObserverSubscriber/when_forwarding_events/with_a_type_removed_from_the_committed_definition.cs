// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_type_removed_from_the_committed_definition : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result;

    async Task Establish()
    {
        var definitions = _storage.GetEventStore("Lobby").EventStoreSubscriptions;
        var definition = new EventStoreSubscriptionDefinition("subscription", "Admin", [new EventType("event-type-1", 1), new EventType("event-type-2", 1), new EventType("event-type-3", 1)]);
        definitions.Get("subscription").Returns(definition);
        var inFlight = _events;
        _events = [CreateEvent(41UL, "event-type-3")];
        await Forward();
        _inboxSequence.ClearReceivedCalls();

        definitions.Get("subscription").Returns(definition with { EventTypes = [new EventType("event-type-1", 1), new EventType("event-type-2", 1)] });
        _events = inFlight;
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_only_the_types_in_the_committed_definition() =>
        ForwardedEvents().Select(@event => @event.EventType.Id).ShouldEqual([(EventTypeId)"event-type-1", (EventTypeId)"event-type-2"]);
    [Fact] void should_acknowledge_the_skipped_event_without_failing_the_batch() =>
        (_result.State, _result.LastSuccessfulObservation).ShouldEqual((ObserverSubscriberState.Ok, (EventSequenceNumber)44UL));
}
