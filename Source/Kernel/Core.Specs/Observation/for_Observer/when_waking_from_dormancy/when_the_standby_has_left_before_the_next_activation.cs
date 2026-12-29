// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The silo stops before the observer is handed over, and the standby has left too when the next activation looks for it.
/// </summary>
public class when_the_standby_has_left_before_the_next_activation : given.a_woken_observer_that_stopped_before_a_standby_took_over
{
    async Task Because()
    {
        await WakeAndStop(DeactivationReasonCode.ShuttingDown);
        _connectedClients.IsConnected(Arg.Any<ConnectionId>()).Returns(false);
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_drop_the_record() => _stateStorage.State.DurableSubscription.ShouldBeNull();
}
