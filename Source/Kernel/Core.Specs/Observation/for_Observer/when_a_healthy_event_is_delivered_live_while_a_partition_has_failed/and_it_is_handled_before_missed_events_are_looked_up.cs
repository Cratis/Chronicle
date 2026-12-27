// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

public class and_it_is_handled_before_missed_events_are_looked_up : given.a_healthy_event_delivered_live_after_the_first_lap
{
    async Task Because()
    {
        await ConcludeFirstLap();
        await RunStartedCatchUps();
    }

    [Fact] void should_deliver_it_once() => _delivered.ShouldEqual([3UL]);
}
