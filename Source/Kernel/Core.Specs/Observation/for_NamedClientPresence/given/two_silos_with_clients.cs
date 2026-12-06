// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_NamedClientPresence.given;

public class two_silos_with_clients : Specification
{
    protected IGrainFactory _grainFactory;
    protected SiloAddress _first;
    protected SiloAddress _second;
    protected IConnectedClients _firstClients;
    protected IConnectedClients _secondClients;
    protected IManagementGrain _management;
    protected NamedClientPresence _presence;

    void Establish()
    {
        _first = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
        _second = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 1);
        _firstClients = Substitute.For<IConnectedClients>();
        _secondClients = Substitute.For<IConnectedClients>();
        _management = Substitute.For<IManagementGrain>();
        _management.GetHosts(true).Returns(new Dictionary<SiloAddress, SiloStatus> { [_first] = SiloStatus.Active, [_second] = SiloStatus.Active });
        _grainFactory = Substitute.For<IGrainFactory>();
        _grainFactory.GetGrain<IManagementGrain>(0, Arg.Any<string>()).Returns(_management);
        _grainFactory.GetGrain<IConnectedClients>(_first.ToParsableString(), Arg.Any<string>()).Returns(_firstClients);
        _grainFactory.GetGrain<IConnectedClients>(_second.ToParsableString(), Arg.Any<string>()).Returns(_secondClients);
        _presence = new(_grainFactory);
    }

    protected ObserverDurableSubscription Record(string connection, params ObserverDurableSubscriptionStandby[] standbys) =>
        new(ObserverSubscriptionKind.ClientReactor, false, null, [new(connection, _first.ToParsableString())], standbys);

    protected ObserverDurableSubscriptionStandby Standby(string connection) =>
        new(connection, _first.ToParsableString(), [], false, null, false, false);
}
