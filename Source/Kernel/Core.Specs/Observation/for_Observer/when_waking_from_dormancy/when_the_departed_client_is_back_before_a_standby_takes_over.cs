// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The client that held the observer is not found when it wakes, but is connected when the observer is handed over.
/// </summary>
public class when_the_departed_client_is_back_before_a_standby_takes_over : given.a_dormant_client_observer_with_a_standby
{
    ObserverSubscription _subscription;

    void Establish() => _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);

    async Task Because()
    {
        await Wake();
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(true);
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_leave_the_observer_with_the_client_that_held_it() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_activeClient.ConnectionId);
    [Fact] void should_keep_the_standby() => _stateStorage.State.DurableSubscription!.Standbys!.Select(standby => standby.ConnectionId).ShouldContainOnly(_client.ConnectionId.Value);
}
