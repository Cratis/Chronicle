// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// The failed partition's retry reads from event 0 and handles the held-back event 2 as well.
/// </summary>
public class and_its_retry_reads_past_the_held_back_event : given.a_held_back_event_above_the_failed_position
{
    async Task Because() => await _observer.FailedPartitionRecovered("failed", 2UL, 2UL);

    [Fact] void should_not_deliver_the_held_back_event_again() => _partitionCatchUps.ShouldBeEmpty();
    [Fact] void should_have_nothing_held_back() => (_stateStorage.State.HeldBackDeliveries ?? []).ShouldBeEmpty();
    [Fact] void should_deliver_the_healthy_event_once() => _delivered.ShouldEqual([3UL]);
}
