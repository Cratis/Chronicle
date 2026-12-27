// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_a_partial_recovery_read_past_another_partition : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    void Establish()
    {
        _events.Append(44, partition.Value.ToString()!);
    }

    async Task Because()
    {
        await _observer.FailedPartitionPartiallyRecovered(partition, 44UL);
        await RestartAndCatchUp();
    }

    [Fact] void should_handle_the_other_partition_after_restart() => _receivedByHealthyClient.ShouldContain(_undelivered);
}
