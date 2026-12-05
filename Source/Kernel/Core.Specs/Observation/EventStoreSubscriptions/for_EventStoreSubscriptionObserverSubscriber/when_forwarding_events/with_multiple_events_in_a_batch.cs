// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_multiple_events_in_a_batch : given.a_subscriber_with_events
{
    async Task Because() => await Forward();

    [Fact] async Task should_only_read_one_definition() => await _storage.GetEventStore("Lobby").EventStoreSubscriptions.Received(1).Get(Arg.Any<EventStoreSubscriptionId>());
    [Fact] async Task should_not_scan_definitions() => await _storage.GetEventStore("Lobby").EventStoreSubscriptions.DidNotReceive().GetAll();
    [Fact] void should_forward_all_events() => AppendCalls().ShouldEqual(_events.Length);
}
