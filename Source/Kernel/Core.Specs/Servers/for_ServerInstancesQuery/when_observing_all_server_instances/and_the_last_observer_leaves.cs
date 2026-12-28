// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_the_last_observer_leaves : given.a_cluster_with_two_silos
{
    readonly List<IEnumerable<ServerInstanceDetails>> _receivedOnReturn = [];
    readonly CancellationTokenSource _firstLifetime = new();
    readonly CancellationTokenSource _secondLifetime = new();
    bool _firstCompleted;
    int _pollsAfterFirstLeft;
    int _pollsAfterLastLeft;

    void Because()
    {
        using var first = _query.ObserveAll(_firstLifetime.Token).Subscribe(_ => { }, () => _firstCompleted = true);
        using var second = _query.ObserveAll(_secondLifetime.Token).Subscribe(_ => { });
        _firstLifetime.Cancel();
        _scheduler.AdvanceBy(_interval);
        _pollsAfterFirstLeft = Polls();
        _secondLifetime.Cancel();
        _scheduler.AdvanceBy(_interval * 3);
        _pollsAfterLastLeft = Polls();

        _firstServerInstance.GetMetrics().Returns(new Concepts.Servers.ServerInstanceMetrics { CpuUsagePercentage = 99, WorkingSetBytes = 3_000 });
        using var returning = _query.ObserveAll(CancellationToken.None).Subscribe(_receivedOnReturn.Add);
        _scheduler.AdvanceBy(TimeSpan.FromTicks(1));
    }

    void Destroy()
    {
        _firstLifetime.Dispose();
        _secondLifetime.Dispose();
    }

    [Fact] void should_complete_the_cancelled_observer() => _firstCompleted.ShouldBeTrue();
    [Fact] void should_keep_polling_for_the_remaining_observer() => _pollsAfterFirstLeft.ShouldEqual(2);
    [Fact] void should_stop_polling_when_nobody_is_left() => _pollsAfterLastLeft.ShouldEqual(2);
    [Fact] void should_only_give_a_returning_observer_a_fresh_snapshot() =>
        _receivedOnReturn.Select(snapshot => snapshot.Single(_ => _.Id == _firstSilo.ToParsableString()).MemoryUsageBytes).ShouldContainOnly(3_000);
}
