// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator.given;

/// <summary>
/// Drives a lookup's clock and its current one-shot timer without waiting for wall time.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    long _ticks;
    ManualTimer? _timer;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state, GetTimestamp() + dueTime.Ticks);
        Volatile.Write(ref _timer, timer);
        return timer;
    }

    /// <summary>
    /// Moves the clock forward and fires the timer if due.
    /// </summary>
    /// <param name="by">The time to advance.</param>
    public void Advance(TimeSpan by)
    {
        var now = Interlocked.Add(ref _ticks, by.Ticks);
        Volatile.Read(ref _timer)?.FireIfDue(now);
    }

    sealed class ManualTimer(TimerCallback callback, object? state, long dueAt) : ITimer
    {
        int _disposed;

        /// <summary>
        /// Fires the callback once if the timer is due and still active.
        /// </summary>
        /// <param name="now">The current timestamp.</param>
        public void FireIfDue(long now)
        {
            if (now >= dueAt && Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                callback(state);
            }
        }

        /// <inheritdoc/>
        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();

        /// <inheritdoc/>
        public void Dispose() => Interlocked.Exchange(ref _disposed, 1);

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
