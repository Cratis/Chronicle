// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>Returns an observation start permit once, including when synchronous delivery or termination races subscription.</summary>
internal sealed class ObserverStartLease
{
    /// <summary>
    /// Gets the maximum delay supported by the system timer.
    /// </summary>
    internal static readonly TimeSpan MaxTimerDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    /// <summary>
    /// Gets the no-op lease used when start pacing is disabled.
    /// </summary>
    internal static readonly ObserverStartLease Disabled = new();

    readonly Action? _returnPermit;
    readonly TimeProvider? _timeProvider;
    readonly TimeSpan _settle;
    readonly Lock _sync = new();
    readonly CancellationTokenRegistration _cancellation;
    ITimer? _timer;
    long _openedAt;
    int _released;

    /// <summary>Initializes a lease that returns its slot if the handler stops.</summary>
    /// <param name="returnPermit">Returns the acquired slot to the pacer.</param>
    /// <param name="timeProvider">The clock for the settle window.</param>
    /// <param name="settle">The duration of the settle window.</param>
    /// <param name="cancellationToken">The stopping token of the handler.</param>
    internal ObserverStartLease(Action returnPermit, TimeProvider timeProvider, TimeSpan settle, CancellationToken cancellationToken)
    {
        _returnPermit = returnPermit;
        _timeProvider = timeProvider;
        _settle = settle;

        // Do not expose a partly initialized registration to a callback running during Register.
        lock (_sync)
        {
            _cancellation = cancellationToken.Register(static state => ((ObserverStartLease)state!).Release(), this);
            if (Volatile.Read(ref _released) != 0)
            {
                _cancellation.Unregister();
            }
        }
    }

    ObserverStartLease()
    {
    }

    /// <summary>Starts settling after the local subscription has been established.</summary>
    internal void Opened()
    {
        if (_timeProvider is null || Volatile.Read(ref _released) != 0)
        {
            return;
        }

        lock (_sync)
        {
            if (_timer is null && Volatile.Read(ref _released) == 0)
            {
                _openedAt = _timeProvider.GetTimestamp();
                _timer = _timeProvider.CreateTimer(
                    static state => ((ObserverStartLease)state!).Settle(),
                    this,
                    Slice(_settle),
                    Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>Returns a window that could not be opened.</summary>
    internal void Return() => Release();

    /// <summary>Returns a window on delivery, stream termination, cancellation, or settle time.</summary>
    internal void Release()
    {
        if (_returnPermit is null || Interlocked.Exchange(ref _released, 1) != 0)
        {
            return;
        }

        try
        {
            lock (_sync)
            {
                _cancellation.Unregister();
                _timer?.Dispose();
            }
        }
        finally
        {
            _returnPermit();
        }
    }

    static TimeSpan Slice(TimeSpan duration) => duration <= MaxTimerDelay ? duration : MaxTimerDelay;

    void Settle()
    {
        lock (_sync)
        {
            var remaining = _settle - _timeProvider!.GetElapsedTime(_openedAt);
            if (remaining > TimeSpan.Zero)
            {
                _timer?.Change(Slice(remaining), Timeout.InfiniteTimeSpan);
                return;
            }
        }

        Release();
    }
}
