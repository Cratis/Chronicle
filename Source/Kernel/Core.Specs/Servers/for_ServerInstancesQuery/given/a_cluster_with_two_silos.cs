// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reactive.Concurrency;
using Cratis.Chronicle.Concepts.Servers;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.given;

public class a_cluster_with_two_silos : Specification
{
    protected static readonly TimeSpan _interval = TimeSpan.FromSeconds(new ChronicleOptions().Servers.ObserveIntervalSeconds);
    protected SiloAddress _firstSilo = default!;
    protected SiloAddress _secondSilo = default!;
    protected IServerInstance _firstServerInstance = default!;
    protected IServerInstance _secondServerInstance = default!;
    protected IManagementGrain _management = default!;
    protected HistoricalScheduler _scheduler = default!;
    protected ServerInstancesQuery _query = default!;

    void Establish()
    {
        _firstSilo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
        _secondSilo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 2);

        _firstServerInstance = Substitute.For<IServerInstance>();
        _firstServerInstance.GetMetrics().Returns(new ServerInstanceMetrics { CpuUsagePercentage = 12.5, WorkingSetBytes = 1_000 });

        _secondServerInstance = Substitute.For<IServerInstance>();
        _secondServerInstance.GetMetrics().Returns(new ServerInstanceMetrics { CpuUsagePercentage = 42, WorkingSetBytes = 2_000 });

        _management = Substitute.For<IManagementGrain>();
        _management.GetHosts(true).Returns(new Dictionary<SiloAddress, SiloStatus>
        {
            [_firstSilo] = SiloStatus.Active,
            [_secondSilo] = SiloStatus.Active
        });

        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IManagementGrain>(Arg.Any<long>(), Arg.Any<string>()).Returns(_management);
        grainFactory.GetGrain<IServerInstance>(_firstSilo.ToParsableString(), Arg.Any<string>()).Returns(_firstServerInstance);
        grainFactory.GetGrain<IServerInstance>(_secondSilo.ToParsableString(), Arg.Any<string>()).Returns(_secondServerInstance);

        _scheduler = new HistoricalScheduler();
        _query = new ServerInstancesQuery(grainFactory, Options.Create(new ChronicleOptions()), NullLogger<ServerInstancesQuery>.Instance, _scheduler);
    }

    protected int Polls() => _management.ReceivedCalls().Count();
}
