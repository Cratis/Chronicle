// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_scheduling;

public class content_that_does_not_satisfy_the_schema : given.a_scheduled_appends_grain
{
    ScheduleAppendResult _result;

    async Task Because() => _result = await Schedule(_now.AddDays(14), Event() with { Content = new JsonObject { ["other"] = 1 } });

    [Fact] void should_reject_it() => _result.Status.ShouldEqual(ScheduleAppendStatus.Rejected);
    [Fact] void should_say_why() => _result.Errors.ShouldNotBeEmpty();
    [Fact] async Task should_store_nothing() => (await Pending()).ShouldBeEmpty();
}
