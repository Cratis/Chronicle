// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_the_client_disconnects_from_the_live_query : given.a_cluster_with_two_silos
{
    readonly List<IEnumerable<ServerInstanceDetails>> _received = [];

    void Because()
    {
        using (ServerInstanceDetails.AllServerInstances(_query).Subscribe(_received.Add))
        {
            _scheduler.AdvanceBy(_interval / 2);
        }

        _scheduler.AdvanceBy(_interval * 3);
    }

    [Fact] void should_have_received_a_snapshot() => _received.Count.ShouldEqual(1);
    [Fact] void should_stop_polling() => Polls().ShouldEqual(1);
}
