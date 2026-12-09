// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling;

public class and_a_queued_attempt_goes_stale_before_its_predecessor_releases : given.a_scheduler
{
    async Task Because()
    {
        var first = ScheduleRejectable("a", "a1");
        await Started("a1");
        var stale = ScheduleRejectable("a", "a2", Now.AddSeconds(5));
        Advance(TimeSpan.FromSeconds(6));
        var fresh = ScheduleRejectable("a", "a3", Now.AddSeconds(5));
        Release("a3");
        Release("a2");
        Release("a1");
        await Task.WhenAll(first, stale, fresh).WaitAsync(_deadline);
    }

    [Fact] void should_reject_the_stale_attempt_once() => RejectedWith("a2").ShouldEqual([DeliveryRejection.Stale]);
    [Fact] void should_not_run_the_stale_attempt() => IndexOf("a2:start").ShouldEqual(-1);
    [Fact] void should_run_the_fresh_attempt_after_the_predecessor() => IndexOf("a3:start").ShouldBeGreaterThan(IndexOf("a1:end"));
}
