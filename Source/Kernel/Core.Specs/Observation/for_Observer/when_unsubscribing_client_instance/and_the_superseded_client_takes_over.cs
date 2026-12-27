// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_unsubscribing_client_instance;

public class and_the_superseded_client_takes_over : given.an_observer_with_a_superseded_client
{
    int _writesOfASubscribe;
    ObserverSubscription _subscription;

    async Task Establish()
    {
        // The first client registers again and replaces the active one, which makes the active client the superseded one.
        await _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [superseded_event_type], SiloAddress.Zero, _supersededClient);
        _writesOfASubscribe = _storageStats.Writes;
        _storageStats.ResetCounts();
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(true);
    }

    async Task Because()
    {
        await _observer.UnsubscribeIfMatchesClient(_supersededClient.ConnectionId);
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_hand_over_to_the_other_client() => _subscription.Targets[0].ConnectedClient!.ConnectionId.ShouldEqual(_activeClient.ConnectionId);
    [Fact] void should_write_state_only_for_the_subscribe_that_takes_over() => _storageStats.Writes.ShouldEqual(_writesOfASubscribe);
}
