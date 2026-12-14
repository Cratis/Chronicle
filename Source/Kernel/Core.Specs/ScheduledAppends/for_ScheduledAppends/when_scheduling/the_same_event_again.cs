// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_scheduling;

public class the_same_event_again : given.a_scheduled_appends_grain
{
    ScheduleAppendResult _result;

    async Task Establish() => await Schedule(_now.AddDays(14));

    async Task Because() => _result = await Schedule(_now.AddDays(14));

    [Fact] void should_say_it_was_already_scheduled() => _result.Status.ShouldEqual(ScheduleAppendStatus.AlreadyScheduled);
    [Fact] void should_keep_the_revision() => _result.Revision.ShouldEqual(1);
}
