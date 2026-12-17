// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_an_empty_committed_definition : given.a_subscriber_with_events
{
    ObserverSubscriberResult _result;

    void Establish() => _storage.GetEventStore("Lobby").EventStoreSubscriptions.Get("subscription").Returns(
        new EventStoreSubscriptionDefinition("subscription", SourceEventStore, []));

    async Task Because() => _result = await Forward();

    [Fact] void should_not_forward_any_event() => (AppendCalls() + BatchAppendCalls()).ShouldEqual(0);
    [Fact] void should_acknowledge_and_move_past_the_batch() =>
        (_result.State, _result.LastSuccessfulObservation).ShouldEqual((ObserverSubscriberState.Ok, _events[^1].Context.SequenceNumber));
}
