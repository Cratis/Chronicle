// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_another_silo_holds_the_stream_of_a_recorded_client : given.a_dormant_client_observer
{
    static readonly SiloAddress _otherSilo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 1);
    readonly IObserverStreams _otherStreams = Substitute.For<IObserverStreams>();

    protected override Concepts.System.SemanticVersion ReleaseWhenWaking => ClusterReleaseBoundary.StoppedObserving;

    protected override Dictionary<SiloAddress, SiloStatus> ActiveSilos() => new()
    {
        [SiloAddress.Zero] = SiloStatus.Active,
        [_otherSilo] = SiloStatus.Active
    };

    protected override IObserverStreams ObserverStreamsOf(string silo) =>
        silo == _otherSilo.ToParsableString() ? _otherStreams : _observerStreams;

    async Task Because()
    {
        _observerStreams.HasStoppedObserving(_client.ConnectionId, Arg.Any<ObserverKey>()).Returns(true);
        _otherStreams.HasStoppedObserving(_client.ConnectionId, Arg.Any<ObserverKey>()).Returns(false);
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_hand_the_observer_to_the_client() => (await _observer.IsSubscribed()).ShouldBeTrue();
}
