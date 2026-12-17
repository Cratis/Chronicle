// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_the_first_wake_fails : given.an_event_sequence_with_schedules
{
    readonly given.RepairClock _clock = new();

    /// <inheritdoc/>
    protected override TimeProvider EventTimeProvider => _clock;

    void Establish()
    {
        _clock.TimerCreated = _clock.Advance;
        _scheduler.Wake().Returns(Task.FromException(new InvalidOperationException()), Task.CompletedTask);
    }

    async Task Because()
    {
        _result = await AppendWithSchedules(Schedule("trial:vessel-1"));
        await _eventSequence.ScheduledAppendsArming;
    }

    [Fact] void should_return_success_and_retry_the_wake()
    {
        _result.IsSuccess.ShouldBeTrue();
        _scheduler.Received(2).Wake();
    }
}
