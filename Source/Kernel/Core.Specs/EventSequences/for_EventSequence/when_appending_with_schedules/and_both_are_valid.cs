// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_both_are_valid : given.an_event_sequence_with_schedules
{
    ScheduledAppend? _scheduled;

    async Task Because()
    {
        _result = await AppendWithSchedules(Schedule("trial:vessel-1"));
        _scheduled = await _schedules.Get(SequenceId.Value, "trial:vessel-1");
    }

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_append_the_event() => _durableStorage.Events.Count.ShouldEqual(1);
    [Fact] void should_schedule_the_append() => _scheduled?.Due.ShouldEqual(_due);
    [Fact] void should_wake_the_scheduled_appends_so_the_schedule_is_armed() => _scheduler.Received(1).Wake();
    [Fact] void should_report_the_schedule_as_scheduled() => _result.Schedules.Single().Status.ShouldEqual(ScheduleAppendStatus.Scheduled);
    [Fact] void should_not_read_the_schedules_back() => _scheduleReads.ReceivedCalls().ShouldBeEmpty();
}
