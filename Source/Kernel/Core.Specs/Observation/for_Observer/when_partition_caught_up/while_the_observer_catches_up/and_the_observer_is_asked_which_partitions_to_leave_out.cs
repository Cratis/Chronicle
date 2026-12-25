// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

public class and_the_observer_is_asked_which_partitions_to_leave_out : given.a_partition_with_its_own_catch_up
{
    IEnumerable<Key> _whileItCatchesUp = [];
    IEnumerable<Key> _afterItsReport = [];
    IEnumerable<Key> _afterTheConclusion = [];

    async Task Establish()
    {
        await StartObserverCatchUp();
        _whileItCatchesUp = [.. await _observer.GetFailedPartitionKeys()];
        await ReportThePartition();
        _afterItsReport = [.. await _observer.GetFailedPartitionKeys()];
        await ConcludeObserverCatchUp();
    }

    async Task Because() => _afterTheConclusion = [.. await _observer.GetFailedPartitionKeys()];

    [Fact] void should_leave_the_partition_out_while_it_catches_up() => _whileItCatchesUp.ShouldContain(_waitingPartition);
    [Fact] void should_leave_the_partition_out_after_its_report() => _afterItsReport.ShouldContain(_waitingPartition);
    [Fact] void should_not_leave_the_partition_out_after_the_conclusion() => _afterTheConclusion.ShouldNotContain(_waitingPartition);
}
