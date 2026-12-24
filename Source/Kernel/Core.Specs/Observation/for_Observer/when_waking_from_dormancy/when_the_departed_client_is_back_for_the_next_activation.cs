// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The activation ends before the standby has taken over, and the client that held the observer is connected when the next one wakes.
/// </summary>
public class when_the_departed_client_is_back_for_the_next_activation : given.a_woken_observer_that_stopped_before_a_standby_took_over
{
    ObserverSubscription _subscription;

    async Task Because()
    {
        await WakeAndStop(DeactivationReasonCode.ShuttingDown);
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(true);
        await Wake();
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_leave_the_observer_with_the_client_that_held_it() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_activeClient.ConnectionId);
    [Fact] void should_observe_what_that_client_registered() => _subscription.EventTypes.ShouldContainOnly(active_event_type);
    [Fact] void should_record_that_client_as_the_target() => _stateStorage.State.DurableSubscription!.Targets.Select(target => target.ConnectionId).ShouldContainOnly(_activeClient.ConnectionId.Value);
    [Fact] void should_keep_the_standby() => _stateStorage.State.DurableSubscription!.Standbys!.Select(standby => standby.ConnectionId).ShouldContainOnly(_client.ConnectionId.Value);
}
