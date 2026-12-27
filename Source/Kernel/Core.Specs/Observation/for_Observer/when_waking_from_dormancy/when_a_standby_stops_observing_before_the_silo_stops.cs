// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_standby_stops_observing_before_the_silo_stops : given.a_dormant_client_observer_with_a_standby
{
    async Task Because()
    {
        await Wake();
        await _observer.UnsubscribeIfMatchesClient(_client.ConnectionId);

        // Only the active client's connection closes. The standby stopped observing but stayed connected.
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_not_hand_the_observer_to_the_departed_standby() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
