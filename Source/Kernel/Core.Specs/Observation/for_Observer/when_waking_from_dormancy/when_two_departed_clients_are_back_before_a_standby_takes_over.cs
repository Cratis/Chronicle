// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// Two instances of a client held the observer, and both are connected again when it is handed over: one takes over, and the other
/// is left to join it through its own restoration.
/// </summary>
public class when_two_departed_clients_are_back_before_a_standby_takes_over : given.a_dormant_client_observer_with_a_standby
{
    ConnectedClient _otherActiveClient;
    ObserverSubscription _subscription;

    protected override async Task BeforeGoingDormant()
    {
        await base.BeforeGoingDormant();
        _otherActiveClient = new ConnectedClient { ConnectionId = "c-connection", Version = "2.0.0" };
        _connectedClients.GetConnectedClient(_otherActiveClient.ConnectionId).Returns(_otherActiveClient);
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [active_event_type], SiloAddress.Zero, _otherActiveClient);
        await _silo.TimerRegistry.FireAllAsync();
        await _observer.ReceiveReminder(Observer.AlertReminderName, default);
    }

    void Establish() => BothAreConnected(false);

    async Task Because()
    {
        await Wake();
        BothAreConnected(true);
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_have_recorded_both_as_targets() => _stored.DurableSubscription!.Targets.Select(target => target.ConnectionId).ShouldContainOnly(_activeClient.ConnectionId.Value, _otherActiveClient.ConnectionId.Value);
    [Fact] void should_hand_the_observer_to_one_of_them() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_otherActiveClient.ConnectionId);
    [Fact] async Task should_leave_the_other_to_be_restored() => (await _observer.KnowsClient(_activeClient.ConnectionId)).ShouldBeFalse();
    [Fact] void should_keep_only_the_standby_as_a_standby() => _stateStorage.State.DurableSubscription!.Standbys!.Select(standby => standby.ConnectionId).ShouldContainOnly(_client.ConnectionId.Value);

    void BothAreConnected(bool connected)
    {
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(connected);
        _connectedClients.IsConnected(_otherActiveClient.ConnectionId).Returns(connected);
    }
}
