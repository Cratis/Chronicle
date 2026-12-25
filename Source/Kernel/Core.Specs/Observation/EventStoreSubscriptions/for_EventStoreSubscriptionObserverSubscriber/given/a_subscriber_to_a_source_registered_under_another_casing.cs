// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.given;

public class a_subscriber_to_a_source_registered_under_another_casing : a_subscriber_with_events
{
    internal CommittedSubscriptionEvents _history;
    protected EventStoreSubscriptionDefinition _definition;
    protected ObserverSubscriberResult _result;

    protected override EventStoreName SourceEventStore => "Orders";

    void Establish()
    {
        _definition = new("subscription", "orders", [new EventType("event-type-1", EventTypeGeneration.First)]);
        _history = new(_storage.GetEventStore("Lobby"), "Lobby");
        _silo.AddService(_history.Serializer);
        _storage.GetEventStores().Returns(["Orders", "Lobby"]);
        _events = [_events[0]];
    }
}
