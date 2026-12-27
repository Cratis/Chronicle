// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_a_partition_replay_read_past_another_partition : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    async Task Establish()
    {
        await _observer.ClearFailedPartitions();
        _events.Append(44, partition.Value.ToString()!);
    }

    async Task Because()
    {
        await _observer.PartitionReplayed(partition, 44UL, [EventType.Unknown]);
        await RestartAndCatchUp();
    }

    [Fact] void should_handle_the_other_partition_after_restart() => _receivedByHealthyClient.ShouldContain(_undelivered);
}
