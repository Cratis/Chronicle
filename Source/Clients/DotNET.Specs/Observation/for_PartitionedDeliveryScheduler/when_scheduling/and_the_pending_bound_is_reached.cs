// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling;

public class and_the_pending_bound_is_reached : given.a_scheduler
{
    protected override int MaxPendingDeliveries => 2;

    async Task Because()
    {
        var first = ScheduleRejectable("a", "a1");
        var successor = ScheduleRejectable("a", "a2");
        await Started("a1");
        Release("rejected");
        await ScheduleRejectable("b", "rejected").WaitAsync(_deadline);

        Release("a1");
        await first.WaitAsync(_deadline);
        Release("admitted");
        await ScheduleRejectable("b", "admitted").WaitAsync(_deadline);
        Release("a2");
        await successor.WaitAsync(_deadline);
    }

    [Fact] void should_reject_at_the_bound() => RejectedWith("rejected").ShouldEqual([DeliveryRejection.QueueFull]);
    [Fact] void should_not_run_rejected_work() => IndexOf("rejected:start").ShouldEqual(-1);
    [Fact] void should_admit_again_as_soon_as_an_attempt_finishes() => IndexOf("admitted:start").ShouldBeGreaterThan(IndexOf("a1:end"));
    [Fact] void should_keep_same_partition_work_in_order() => IndexOf("a2:start").ShouldBeGreaterThan(IndexOf("a1:end"));
}
