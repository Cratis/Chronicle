// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_the_cluster_membership_cannot_be_read : given.a_cluster_with_two_silos
{
    readonly List<IEnumerable<ServerInstanceDetails>> _received = [];
    Exception? _error;
    int _receivedWhileFailing;

    void Establish()
    {
        var hosts = new Dictionary<SiloAddress, SiloStatus> { [_firstSilo] = SiloStatus.Active };
        _management.GetHosts(true).Returns(
            _ => Task.FromException<Dictionary<SiloAddress, SiloStatus>>(new TimeoutException()),
            _ => Task.FromResult(hosts));
        _management.ClearReceivedCalls();
    }

    void Because()
    {
        using var subscription = _query.ObserveAll(CancellationToken.None).Subscribe(_received.Add, error => _error = error);
        _scheduler.AdvanceBy(TimeSpan.FromTicks(1));
        _receivedWhileFailing = _received.Count;
        _scheduler.AdvanceBy(_interval * 1.5);
    }

    [Fact] void should_not_report_an_empty_cluster() => _receivedWhileFailing.ShouldEqual(0);
    [Fact] void should_deliver_the_next_successful_poll() => _received.Count.ShouldEqual(1);
    [Fact] void should_not_fail_the_stream() => _error.ShouldBeNull();
}
