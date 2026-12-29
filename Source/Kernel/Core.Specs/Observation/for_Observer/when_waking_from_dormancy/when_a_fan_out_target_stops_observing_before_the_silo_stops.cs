// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_fan_out_target_stops_observing_before_the_silo_stops : given.a_dormant_client_observer
{
    ConnectedClient _otherClient;

    protected override async Task BeforeGoingDormant()
    {
        _otherClient = new ConnectedClient { ConnectionId = "b-connection", Version = _client.Version };
        _connectedClients.GetConnectedClient(_otherClient.ConnectionId).Returns(_otherClient);
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _otherClient);
        await _silo.TimerRegistry.FireAllAsync();
        await _observer.ReceiveReminder(Observer.AlertReminderName, default);
    }

    async Task Because()
    {
        await Wake();
        await _observer.UnsubscribeIfMatchesClient(_client.ConnectionId);

        // The target that stopped observing is still connected when the other target's connection closes.
        _connectedClients.IsConnected(_otherClient.ConnectionId).Returns(false);
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_not_restore_the_departed_target() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
