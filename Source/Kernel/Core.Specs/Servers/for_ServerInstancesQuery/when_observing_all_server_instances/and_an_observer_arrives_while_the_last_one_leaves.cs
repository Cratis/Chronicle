// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_an_observer_arrives_while_the_last_one_leaves : given.a_cluster_with_two_silos
{
    readonly List<IEnumerable<ServerInstanceDetails>> _received = [];
    IDisposable? _arriving;
    int _pollsWhenLeaving;

    void Because()
    {
        var leaving = _query.ObserveAll(CancellationToken.None).Subscribe(_ => { });
        _scheduler.AdvanceBy(_interval / 2);
        _pollsWhenLeaving = Polls();
        _firstServerInstance.GetMetrics().Returns(new Concepts.Servers.ServerInstanceMetrics { CpuUsagePercentage = 99, WorkingSetBytes = 3_000 });

        // Leaving cancels the pause between polls, which is in the middle of tearing the shared polls down.
        _scheduler.OnNextCancellation(() => _arriving = _query.ObserveAll(CancellationToken.None).Subscribe(_received.Add));
        leaving.Dispose();
        _scheduler.AdvanceBy(_interval * 1.5);
    }

    void Destroy() => _arriving?.Dispose();

    [Fact] void should_have_arrived_during_the_teardown() => _arriving.ShouldNotBeNull();
    [Fact] void should_keep_polling_for_the_arriving_observer() => (Polls() - _pollsWhenLeaving).ShouldEqual(2);
    [Fact] void should_only_give_the_arriving_observer_a_fresh_snapshot() =>
        _received.Select(snapshot => snapshot.Single(_ => _.Id == _firstSilo.ToParsableString()).MemoryUsageBytes).ShouldContainOnly(3_000);
}
