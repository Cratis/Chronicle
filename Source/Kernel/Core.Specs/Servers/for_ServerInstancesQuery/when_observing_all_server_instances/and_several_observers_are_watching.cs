// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_several_observers_are_watching : given.a_cluster_with_two_silos
{
    readonly List<IEnumerable<ServerInstanceDetails>>[] _received = [[], [], []];
    int _pollsAfterFirstInterval;

    void Because()
    {
        using var first = _query.ObserveAll(CancellationToken.None).Subscribe(_received[0].Add);
        using var second = _query.ObserveAll(CancellationToken.None).Subscribe(_received[1].Add);
        _scheduler.AdvanceBy(_interval);
        _pollsAfterFirstInterval = Polls();
        using var late = _query.ObserveAll(CancellationToken.None).Subscribe(_received[2].Add);
        _scheduler.AdvanceBy(_interval / 2);
    }

    [Fact] void should_poll_once_up_front_and_once_per_interval() => _pollsAfterFirstInterval.ShouldEqual(2);
    [Fact] void should_not_poll_again_for_an_observer_joining_between_polls() => Polls().ShouldEqual(2);
    [Fact] void should_give_every_observer_the_unchanged_snapshot_once() => _received.Select(_ => _.Count).ShouldContainOnly(1, 1, 1);
}
