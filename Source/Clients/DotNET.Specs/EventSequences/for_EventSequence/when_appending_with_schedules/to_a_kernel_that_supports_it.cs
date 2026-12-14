// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class to_a_kernel_that_supports_it : given.a_scheduled_append
{
    static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    AppendManyResult _result;

    async Task Because() => _result = await _eventSequence.AppendManyWithSchedules(
        [new EventForEventSourceId("vessel-1", "granted")],
        [new ScheduledEvent("trial:vessel-1", _due, new EventForEventSourceId("vessel-1", "expired"))]);

    [Fact] void should_send_the_events_and_the_schedules_in_one_request() => _appendRequest.Events.Count().ShouldEqual(1);
    [Fact] void should_send_one_schedule() => _appendRequest.Schedules.Count().ShouldEqual(1);
    [Fact] void should_send_the_key() => _appendRequest.Schedules.Single().Key.ShouldEqual("trial:vessel-1");
    [Fact] void should_send_when_it_is_due() => ((DateTimeOffset)_appendRequest.Schedules.Single().Due).ShouldEqual(_due);
    [Fact] void should_send_the_event_source_of_the_scheduled_event() => _appendRequest.Schedules.Single().Event.EventSourceId.ShouldEqual("vessel-1");
    [Fact] void should_not_use_the_standalone_schedule_call() => _request.ShouldBeNull();
    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_schedule() => _result.Schedules.Single().Status.ShouldEqual(ScheduleAppendStatus.Scheduled);
}
