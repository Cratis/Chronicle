// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Federation.given;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespaceCacheRelease;

public class when_an_active_silo_does_not_acknowledge
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_request_both_silos_but_not_acknowledge_release(bool callTimesOut)
    {
        EventStoreName store = "store";
        EventStoreNamespaceName name = "tenant";
        var clock = new TimerClock();
        var budget = TimeSpan.FromSeconds(1);
        var first = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
        var second = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 2);
        var grainFactory = Substitute.For<IGrainFactory>();
        var management = Substitute.For<IManagementGrain>();
        grainFactory.GetGrain<IManagementGrain>(0).Returns(management);
        management.GetHosts(onlyActive: true).Returns(new Dictionary<SiloAddress, SiloStatus>
        {
            [first] = SiloStatus.Active,
            [second] = SiloStatus.Active
        });
        var failingSilo = Substitute.For<ISiloNamespaceCaches>();
        var otherSilo = Substitute.For<ISiloNamespaceCaches>();
        grainFactory.GetSiloNamespaceCaches(first).Returns(failingSilo);
        grainFactory.GetSiloNamespaceCaches(second).Returns(otherSilo);
        failingSilo.Forget(store, name).Returns(_ => callTimesOut
            ? new TaskCompletionSource<bool>().Task
            : Task.FromException<bool>(new InvalidOperationException()));
        otherSilo.Forget(store, name).Returns(true);

        var release = new NamespaceCacheRelease(grainFactory, NullLogger<NamespaceCacheRelease>.Instance, clock);
        var acknowledged = release.TryForgetEverywhere(store, name, budget);
        await otherSilo.Received(1).Forget(store, name);
        if (callTimesOut) clock.Advance(budget);

        (await acknowledged).ShouldBeFalse();
    }
}
