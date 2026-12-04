// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager.given;

/// <summary>A <see cref="TimeProvider"/> whose time only moves when told to.</summary>
public class ManualTimeProvider : TimeProvider
{
    readonly List<ManualTimer> _timers = [];
    readonly TaskCompletionSource _timerCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    long _ticks = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).Ticks;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state, GetUtcNow() + dueTime, period);
        _timers.Add(timer);
        _timerCreated.TrySetResult();
        return timer;
    }

    /// <summary>Gets the signal that the timer has been scheduled.</summary>
    public Task TimerCreated => _timerCreated.Task;

    /// <summary>Moves the time forward.</summary>
    /// <param name="by">How far.</param>
    public void Advance(TimeSpan by)
    {
        Interlocked.Add(ref _ticks, by.Ticks);
        var now = GetUtcNow();
        foreach (var timer in _timers) timer.FireIfDue(now);
    }

    sealed class ManualTimer(TimerCallback callback, object? state, DateTimeOffset due, TimeSpan period) : ITimer
    {
        DateTimeOffset _due = due;
        int _disposed;

        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();

        public void Dispose() => Interlocked.Exchange(ref _disposed, 1);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public void FireIfDue(DateTimeOffset now)
        {
            while (Volatile.Read(ref _disposed) == 0 && now >= _due)
            {
                _due += period;
                callback(state);
            }
        }
    }
}
