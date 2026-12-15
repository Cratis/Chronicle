// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_a_schedule_is_refused : given.an_event_sequence_with_schedules
{
    async Task Because()
    {
        _result = await AppendWithSchedules(Schedule(string.Empty));
    }

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_say_a_schedule_was_refused() => _result.Errors.ShouldContain(AppendError.SchedulesRefused);
    [Fact] void should_not_wake_the_scheduled_appends() => _scheduler.DidNotReceive().Wake();
    [Fact] void should_append_nothing() => _durableStorage.Events.ShouldBeEmpty();
}
