// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_every_wake_and_its_warning_fail : given.an_event_sequence_with_schedules
{
    readonly given.RepairClock _clock = new();
    Exception? _armingError;

    /// <inheritdoc/>
    protected override TimeProvider EventTimeProvider => _clock;

    /// <inheritdoc/>
    protected override Task<EventSequence> CreateEventSequence()
    {
        _eventSequenceLogger = new WarningThrowingLogger();
        return base.CreateEventSequence();
    }

    void Establish()
    {
        _clock.TimerCreated = _clock.Advance;
        _scheduler.Wake().Returns(Task.FromException(new InvalidOperationException()));
    }

    async Task Because()
    {
        _result = await AppendWithSchedules(Schedule("trial:vessel-1"));
        _armingError = await Catch.Exception(() => _eventSequence.ScheduledAppendsArming);
    }

    [Fact] void should_return_success() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_try_every_wake() => _scheduler.Received(3).Wake();
    [Fact] void should_not_fault_the_arming() => _armingError.ShouldBeNull();

    sealed class WarningThrowingLogger : ILogger<EventSequence>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Warning) throw new InvalidOperationException("The logging provider failed");
        }
    }
}
