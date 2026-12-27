// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The standbys of an outdated record are as outdated as the record, so none of them is offered the observer.
/// </summary>
public class when_an_outdated_record_has_standbys : given.a_dormant_client_observer_with_a_standby
{
    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { AlertLifecycleId = Guid.NewGuid() };
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);
    }

    async Task Because()
    {
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_not_hand_over_to_the_standby() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_drop_the_record_and_its_standbys() => _stateStorage.State.DurableSubscription.ShouldBeNull();
}
