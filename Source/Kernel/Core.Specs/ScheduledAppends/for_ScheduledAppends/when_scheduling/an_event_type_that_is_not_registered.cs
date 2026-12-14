// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_scheduling;

public class an_event_type_that_is_not_registered : given.a_scheduled_appends_grain
{
    ScheduleAppendResult _result;

    void Establish() => _eventTypes.HasFor(_eventType.Id, _eventType.Generation).Returns(false);

    async Task Because() => _result = await Schedule(_now.AddDays(14));

    [Fact] void should_reject_it() => _result.Status.ShouldEqual(ScheduleAppendStatus.Rejected);
    [Fact] void should_say_the_type_is_not_registered() => _result.Errors.Single().ShouldContain("not registered");
    [Fact] async Task should_store_nothing() => (await Pending()).ShouldBeEmpty();
}
