// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// One of two standbys disconnects after the observer woke without its client and before a standby took over: the other one takes over.
/// </summary>
public class when_one_of_two_standbys_disconnects_before_a_standby_takes_over : given.a_dormant_client_observer_with_a_standby
{
    static readonly EventType _newestEventType = new("0d6c3f0c-3c70-4d3a-9c12-2f2f9f0c9d11", EventTypeGeneration.First);
    ConnectedClient _newestClient;
    ObserverSubscription _subscription;

    protected override async Task BeforeGoingDormant()
    {
        await base.BeforeGoingDormant();
        _newestClient = new ConnectedClient { ConnectionId = "c-connection", Version = "3.0.0" };
        _connectedClients.GetConnectedClient(_newestClient.ConnectionId).Returns(_newestClient);
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [_newestEventType], SiloAddress.Zero, _newestClient);
        await _silo.TimerRegistry.FireAllAsync();
        await _observer.ReceiveReminder(Observer.AlertReminderName, default);
    }

    void Establish() => _connectedClients.IsConnected(_newestClient.ConnectionId).Returns(false);

    async Task Because()
    {
        await Wake();
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);
        await _observer.UnsubscribeIfMatchesClient(_activeClient.ConnectionId);
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_hand_the_observer_to_the_other_standby() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_client.ConnectionId);
    [Fact] void should_have_no_standby_left() => (_stateStorage.State.DurableSubscription!.Standbys ?? []).ShouldBeEmpty();
}
