// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_an_older_silo_is_in_the_cluster : given.a_dormant_client_observer
{
    protected override Concepts.System.SemanticVersion ReleaseWhenWaking => new(19, 277, 0);

    async Task Because()
    {
        _connectedClients.HasStoppedObserving(_client.ConnectionId, Arg.Any<ObserverKey>()).Returns(true);
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_hand_the_observer_to_the_client() => (await _observer.IsSubscribed()).ShouldBeTrue();
    [Fact] void should_not_ask_whether_the_client_observes() => _connectedClients.DidNotReceive().HasStoppedObserving(Arg.Any<ConnectionId>(), Arg.Any<ObserverKey>());
}
