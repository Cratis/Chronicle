// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling;

public class and_an_unrejectable_attempt_arrives_at_the_bound : given.a_scheduler
{
    protected override int MaxPendingDeliveries => 1;

    async Task Because()
    {
        var pending = ScheduleRejectable("a", "a1");
        await Started("a1");
        Release("replay");
        await ScheduleUnrejectable("b", "replay", Now.AddSeconds(-1)).WaitAsync(_deadline);
        Release("a1");
        await pending.WaitAsync(_deadline);
    }

    [Fact] void should_run_the_unrejectable_attempt_even_when_stale_and_at_capacity() => IndexOf("replay:start").ShouldBeGreaterThan(IndexOf("a1:start"));
}
