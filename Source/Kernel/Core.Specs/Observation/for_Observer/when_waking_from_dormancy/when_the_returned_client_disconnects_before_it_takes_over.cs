// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The client that held the observer is connected when the next activation wakes, and disconnects before it has the observer back.
/// </summary>
public class when_the_returned_client_disconnects_before_it_takes_over : given.a_woken_observer_that_stopped_before_a_standby_took_over
{
    ObserverSubscription _subscription;

    async Task Because()
    {
        await WakeAndStop(DeactivationReasonCode.ShuttingDown);
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(true);
        await Wake();
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);
        await _observer.UnsubscribeIfMatchesClient(_activeClient.ConnectionId);
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_hand_the_observer_to_the_standby() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_client.ConnectionId);
    [Fact] void should_have_no_standby_left() => (_stateStorage.State.DurableSubscription!.Standbys ?? []).ShouldBeEmpty();
}
