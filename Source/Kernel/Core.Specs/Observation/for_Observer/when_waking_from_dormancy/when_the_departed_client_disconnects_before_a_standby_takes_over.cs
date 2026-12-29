// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The disconnect of the client that held the observer arrives after the observer woke without it and before the standby took over.
/// </summary>
public class when_the_departed_client_disconnects_before_a_standby_takes_over : given.a_dormant_client_observer_with_a_standby
{
    ObserverSubscription _subscription;

    void Establish() => _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);

    async Task Because()
    {
        await Wake();
        await _observer.UnsubscribeIfMatchesClient(_activeClient.ConnectionId);
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_hand_the_observer_to_the_standby() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_client.ConnectionId);
    [Fact] void should_record_the_standby_as_the_target() => _stateStorage.State.DurableSubscription!.Targets.Select(target => target.ConnectionId).ShouldContainOnly(_client.ConnectionId.Value);
}
