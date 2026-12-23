// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.given;

public class a_subscriber_without_a_published_row : a_pinned_subscriber
{
    internal CommittedSubscriptionEvents _history;

    void Establish()
    {
        // Replaces the stubbed row, so nothing is published until a specification saves it.
        _history = new(_storage.GetEventStore("Lobby"), "Lobby");
        _silo.AddService(_history.Serializer);
    }
}
