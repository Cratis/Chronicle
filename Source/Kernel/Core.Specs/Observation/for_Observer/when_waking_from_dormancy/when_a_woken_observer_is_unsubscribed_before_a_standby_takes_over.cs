// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The active client has left and the standby would take over, but the observer is unsubscribed first: the unsubscribe wins.
/// </summary>
public class when_a_woken_observer_is_unsubscribed_before_a_standby_takes_over : given.a_dormant_client_observer_with_a_standby
{
    void Establish() => _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);

    async Task Because()
    {
        await Wake();
        await _observer.Unsubscribe();
        await FinishWake();
    }

    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_not_deliver_anything() => _delivered.Count.ShouldEqual(0);
}
