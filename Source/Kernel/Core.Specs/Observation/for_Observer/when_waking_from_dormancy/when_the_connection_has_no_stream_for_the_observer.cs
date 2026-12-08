// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The record names a connection that is still connected, but whose silo holds no authorized delivery stream for the observer:
/// connected is not enough, so the record is dropped rather than delivered to.
/// </summary>
public class when_the_connection_has_no_stream_for_the_observer : given.a_dormant_client_observer
{
    void Establish()
    {
        Append(EventAt(0));
        _connectedClients.HasObserverStream(Arg.Any<ConnectionId>(), Arg.Any<ObserverKey>(), Arg.Any<ObserverType>()).Returns(false);
    }

    async Task Because() => await Wake();

    [Fact] void should_not_deliver_anything() => _delivered.Count.ShouldEqual(0);
    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_drop_the_record() => _stateStorage.State.DurableSubscription.ShouldBeNull();
    [Fact] async Task should_record_that_a_client_held_it_until_now() => await _eventStoreNamespaceStorage.Observers.Received().SaveLastSeenAt(_observerId, Arg.Any<DateTimeOffset>(), _observerKey.EventSequenceId);
    [Fact] async Task should_ask_for_a_reactor_stream_of_the_connection() => await _connectedClients.Received().HasObserverStream(_client.ConnectionId, _observerKey, ObserverType.Reactor);
}
