// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_scheduling;

public class a_new_due_time_for_a_pending_key : given.a_scheduled_appends_grain
{
    ScheduleAppendResult _result;

    async Task Establish() => await Schedule(_now.AddDays(14));

    async Task Because() => _result = await Schedule(_now.AddDays(30));

    [Fact] void should_say_it_was_scheduled() => _result.Status.ShouldEqual(ScheduleAppendStatus.Scheduled);
    [Fact] void should_replace_it_with_the_next_revision() => _result.Revision.ShouldEqual(2);
    [Fact] async Task should_have_the_new_due_time() => (await _schedules.Get(EventSequenceId, Key))!.Due.ShouldEqual(_now.AddDays(30));
    [Fact] async Task should_still_have_one_schedule_for_the_key() => (await Pending()).Count().ShouldEqual(1);
}
