// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Orleans.TestKit;

namespace Cratis.Chronicle.Clients.for_ObserverStreams.when_asking_whether_a_client_stopped_observing.given;

public class the_streams_of_a_silo : Specification
{
    protected static readonly SiloAddress local_silo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    protected static readonly SiloAddress other_silo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 1);
    protected readonly TestKitSilo _silo = new();
    protected readonly ConnectionId _connection = ConnectionId.New();
    protected readonly ObserverKey _observer = new("observer", "the-store", "the-namespace", EventSequenceId.Log);
    protected IReactorMediator _reactorMediator;

    void Establish()
    {
        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        localSiloDetails.SiloAddress.Returns(local_silo);
        _reactorMediator = Substitute.For<IReactorMediator>();
        _silo.AddService(localSiloDetails);
        _silo.AddService(_reactorMediator);
        _silo.AddService(Substitute.For<IReducerMediator>());
    }

    protected async Task<bool> Ask(SiloAddress silo)
    {
        var streams = await _silo.CreateGrainAsync<ObserverStreams>(silo.ToParsableString());
        return await streams.HasStoppedObserving(_connection, _observer);
    }
}
