// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;

namespace Cratis.Chronicle.Observation.for_ObserverStartPacer.given;

/// <summary>
/// A time provider whose timers only fire when a spec advances the clock, so a delay is awaited as a fact and never as a duration.
/// </summary>
public class StartClock : TimeProvider
{
    readonly object _gate = new();
    readonly List<ClockTimer> _timers = [];
    readonly Channel<bool> _scheduled = Channel.CreateUnbounded<bool>();
    long _ticks;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(GetTimestamp());

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ClockTimer(this, callback, state, dueTime);
        lock (_gate)
        {
            _timers.Add(timer);
        }

        _scheduled.Writer.TryWrite(true);
        return timer;
    }

    /// <summary>
    /// Waits for the next timer creation, without confusing it with a timer from an earlier admission.
    /// </summary>
    /// <returns>A task that completes once the next clock timer is created.</returns>
    public Task WaitForTimer() => _scheduled.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);

    /// <summary>
    /// Moves the clock forward and fire every timer that came due.
    /// </summary>
    /// <param name="duration">How far.</param>
    public void Advance(TimeSpan duration)
    {
        ClockTimer[] due;
        lock (_gate)
        {
            Interlocked.Add(ref _ticks, duration.Ticks);
            _timers.RemoveAll(_ => _.IsDisposed);
            due = [.. _timers.Where(_ => _.DueTicks <= Interlocked.Read(ref _ticks))];
        }

        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    sealed class ClockTimer(StartClock owner, TimerCallback callback, object? state, TimeSpan dueTime) : ITimer
    {
        int _disposed;

        public long DueTicks { get; private set; } = owner.GetTimestamp() + dueTime.Ticks;

        public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            DueTicks = owner.GetTimestamp() + dueTime.Ticks;
            return !IsDisposed;
        }

        public void Fire()
        {
            if (MarkDisposed())
            {
                callback(state);
            }
        }

        public void Dispose() => MarkDisposed();

        public ValueTask DisposeAsync()
        {
            MarkDisposed();
            return ValueTask.CompletedTask;
        }

        bool MarkDisposed()
        {
            return Interlocked.Exchange(ref _disposed, 1) == 0;
        }
    }
}
