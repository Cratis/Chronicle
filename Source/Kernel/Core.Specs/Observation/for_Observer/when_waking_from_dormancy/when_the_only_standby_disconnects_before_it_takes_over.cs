// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The only standby disconnects after the observer woke without its client and before the standby took over: nobody holds the observer.
/// </summary>
public class when_the_only_standby_disconnects_before_it_takes_over : given.a_dormant_client_observer_with_a_standby
{
    ObserverSubscription _subscription;

    void Establish() => _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);

    async Task Because()
    {
        await Wake();
        await _observer.UnsubscribeIfMatchesClient(_client.ConnectionId);
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_not_be_subscribed() => _subscription.IsSubscribed.ShouldBeFalse();
    [Fact] void should_be_disconnected() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Disconnected);
    [Fact] void should_not_record_a_durable_subscription() => _stateStorage.State.DurableSubscription.ShouldBeNull();
}
