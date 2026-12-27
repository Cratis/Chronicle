// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Storage;
using Cratis.Metrics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.Clients.for_ConnectedClients.when_asking_whether_an_observer_was_left.given;

public class a_registry_for_a_silo : Specification
{
    protected static readonly SiloAddress local_silo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    protected static readonly SiloAddress other_silo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 1);
    protected readonly TestKitSilo _silo = new();
    protected readonly ConnectionId _connection = ConnectionId.New();
    protected readonly ObserverKey _observer = new("observer", "the-store", "the-namespace", EventSequenceId.Log);
    protected IReactorMediator _reactorMediator;
    protected IReducerMediator _reducerMediator;

    void Establish()
    {
        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        localSiloDetails.SiloAddress.Returns(local_silo);
        _reactorMediator = Substitute.For<IReactorMediator>();
        _reducerMediator = Substitute.For<IReducerMediator>();
        _silo.AddService(Substitute.For<ILogger<ConnectedClients>>());
        _silo.AddService(Substitute.For<IMeter<ConnectedClients>>());
        _silo.AddService<IOptions<ChronicleOptions>>(Options.Create(new ChronicleOptions()));
        _silo.AddService(Substitute.For<IStorage>());
        _silo.AddService(Substitute.For<IClientDepartureNotifier>());
        _silo.AddService(localSiloDetails);
        _silo.AddService(_reactorMediator);
        _silo.AddService(_reducerMediator);
    }

    protected async Task<bool> Ask(SiloAddress silo)
    {
        var registry = await _silo.CreateGrainAsync<ConnectedClients>(silo.ToParsableString());
        return await registry.HasStoppedObserving(_connection, _observer);
    }
}
