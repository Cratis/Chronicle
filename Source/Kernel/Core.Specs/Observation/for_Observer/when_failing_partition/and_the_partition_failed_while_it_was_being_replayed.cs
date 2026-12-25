// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_the_partition_failed_while_it_was_being_replayed : given.a_partition_replay_of_a_failed_partition
{
    async Task Because()
    {
        await _observer.PartitionFailed(Partition, 2UL, ["bulk write"], string.Empty);
        await ReportReplayFailure();
    }

    [Fact] void should_not_skip_a_failure_the_replay_cannot_prove_it_covered() => _failedPartitionsState.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(1));
}
