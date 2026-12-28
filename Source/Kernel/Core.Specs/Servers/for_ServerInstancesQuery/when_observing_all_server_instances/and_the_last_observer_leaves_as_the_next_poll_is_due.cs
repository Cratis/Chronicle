// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Concurrency;

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_the_last_observer_leaves_as_the_next_poll_is_due : given.a_cluster_with_two_silos
{
    void Because()
    {
        var leaving = _query.ObserveAll(CancellationToken.None).Subscribe(_ => { });

        // Scheduled before the first poll, so it runs just ahead of the next poll, which is due at the same time.
        _scheduler.Schedule(_interval, leaving.Dispose);
        _scheduler.AdvanceBy(_interval * 3);
    }

    [Fact] void should_not_start_the_poll() => Polls().ShouldEqual(1);
}
