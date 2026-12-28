// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Servers;

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.when_observing_all_server_instances;

public class and_one_silo_fails : given.a_cluster_with_two_silos
{
    readonly List<string[]> _received = [];
    Exception? _error;

    void Establish() => _firstServerInstance.GetMetrics().Returns(
        _ => Task.FromException<ServerInstanceMetrics>(new TimeoutException()),
        _ => Task.FromResult(new ServerInstanceMetrics { CpuUsagePercentage = 12.5, WorkingSetBytes = 1_000 }));

    void Because()
    {
        using var subscription = _query
            .ObserveAll(CancellationToken.None)
            .Subscribe(snapshot => _received.Add([.. snapshot.Select(_ => _.Id)]), error => _error = error);
        _scheduler.AdvanceBy(_interval);
        _scheduler.AdvanceBy(TimeSpan.FromTicks(1));
    }

    [Fact] void should_keep_the_healthy_silo() => _received[0].ShouldContainOnly(_secondSilo.ToParsableString());
    [Fact] void should_include_the_failed_silo_once_it_answers() => _received[1].ShouldContainOnly(_firstSilo.ToParsableString(), _secondSilo.ToParsableString());
    [Fact] void should_not_fail_the_stream() => _error.ShouldBeNull();
}
