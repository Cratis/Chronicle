// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// The failed partition's retry ends at event 1, so the held-back event 2 is still owed.
/// </summary>
public class and_its_retry_ends_before_the_held_back_event : given.a_held_back_event_above_the_failed_position
{
    async Task Because() => await _observer.FailedPartitionRecovered("failed", 1UL, 1UL);

    [Fact] void should_catch_the_partition_up_from_the_held_back_event() => _partitionCatchUps.ShouldEqual([2UL]);
    [Fact] void should_deliver_the_healthy_event_once() => _delivered.ShouldEqual([3UL]);
}
