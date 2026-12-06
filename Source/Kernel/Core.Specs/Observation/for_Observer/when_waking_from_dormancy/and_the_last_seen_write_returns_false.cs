// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The time the client was last seen could not be recorded, so the stale record stays: clearing it would leave the sweep no trace of the client.
/// </summary>
public class and_the_last_seen_write_returns_false : given.a_dormant_client_observer
{
    void Establish()
    {
        Append(EventAt(0));
        _connectedClients.IsConnected(Arg.Any<ConnectionId>()).Returns(false);
        _eventStoreNamespaceStorage.Observers.SaveLastSeenAt(_observerId, Arg.Any<DateTimeOffset>(), _observerKey.EventSequenceId).Returns(false);
    }

    async Task Because() => await Wake();

    [Fact] void should_keep_the_record_in_storage() => _stateStorage.State.DurableSubscription.ShouldNotBeNull();
    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
