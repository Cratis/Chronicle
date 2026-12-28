// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Servers;

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_a_poll_outlasts_the_interval : given.a_cluster_with_two_silos
{
    readonly TaskCompletionSource<ServerInstanceMetrics> _slowAnswer = new();

    void Establish() => _firstServerInstance.GetMetrics().Returns(_slowAnswer.Task);

    void Because()
    {
        using var subscription = _query.ObserveAll(CancellationToken.None).Subscribe(_ => { });
        _scheduler.AdvanceBy(_interval * 3);
    }

    [Fact] void should_not_start_another_poll() => Polls().ShouldEqual(1);
}
