// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_asking_whether_a_client_observes_fails : given.a_dormant_client_observer
{
    protected override Concepts.System.SemanticVersion ReleaseWhenWaking => ClusterReleaseBoundary.StoppedObserving;

    async Task Because()
    {
        _connectedClients.HasStoppedObserving(_client.ConnectionId, Arg.Any<ObserverKey>()).Returns(Task.FromException<bool>(new TimeoutException()));
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_hand_the_observer_to_the_client() => (await _observer.IsSubscribed()).ShouldBeTrue();
}
