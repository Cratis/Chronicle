// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// Event 2 of the partition is held back during the first lap, before the partition fails at event 0.
/// </summary>
public class and_an_event_of_the_failed_partition_was_held_back_before_it_failed : given.a_healthy_event_delivered_live_after_the_first_lap
{
    protected override bool HeldBackFloorIsReached => true;

    protected override Task BeforePartitionFails() => HandleLive("failed", 2UL);

    async Task Because()
    {
        await ConcludeFirstLap();
        await RunStartedCatchUps();
    }

    [Fact] void should_deliver_it_once() => _delivered.ShouldEqual([3UL]);
}
