// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// The first live event after an operator cleared the failure belongs to the partition itself, above its held-back event 2.
/// </summary>
public class and_the_partition_gets_a_live_event_after_an_operator_cleared_the_failure : given.a_held_back_event_above_the_failed_position
{
    async Task Because()
    {
        await _observer.ClearFailedPartitions();
        _log.Add((4, "failed"));
        await HandleLive("failed", 4UL);
    }

    [Fact] void should_catch_the_partition_up_from_the_held_back_event() => _partitionCatchUps.ShouldEqual([2UL]);
}
