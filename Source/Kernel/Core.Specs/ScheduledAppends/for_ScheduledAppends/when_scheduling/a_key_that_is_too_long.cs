// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_scheduling;

public class a_key_that_is_too_long : given.a_scheduled_appends_grain
{
    ScheduleAppendResult _result;

    async Task Because() => _result = await Schedule(_now.AddDays(14), key: new string('k', 257));

    [Fact] void should_reject_it() => _result.Status.ShouldEqual(ScheduleAppendStatus.Rejected);
    [Fact] async Task should_store_nothing() => (await Pending()).ShouldBeEmpty();
}
