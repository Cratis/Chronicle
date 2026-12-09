// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling;

public class and_an_attempt_is_already_stale : given.a_scheduler
{
    async Task Because()
    {
        var first = ScheduleRejectable("a", "a1");
        await Started("a1");
        Release("stale");
        await ScheduleRejectable("a", "stale", Now).WaitAsync(_deadline);
        Release("a1");
        await first.WaitAsync(_deadline);
    }

    [Fact] void should_reject_the_attempt_at_admission() => RejectedWith("stale").ShouldEqual([DeliveryRejection.Stale]);
    [Fact] void should_not_run_the_stale_attempt() => IndexOf("stale:start").ShouldEqual(-1);
}
