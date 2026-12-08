// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Kernel infrastructure: tells the projection pipeline of one projection whether anyone is watching it, so work that
/// only serves watchers is skipped when nobody does. Checking the gate does not allocate, lock or call a grain.
/// </summary>
/// <param name="timeProvider">The <see cref="TimeProvider"/> the open period is measured with.</param>
/// <remarks>
/// The gate is opened for a limited time and has to be renewed; a watcher that disappears without being noticed
/// therefore only costs a little extra work until the gate lapses.
/// </remarks>
public sealed class ProjectionWatchGate(TimeProvider timeProvider)
{
    const long KnownClosedMarker = -1;
    const double CloseGraceSeconds = 30;
    readonly TimeProvider _timeProvider = timeProvider;
    long _openUntil;
    long _lastOpened;

    /// <summary>
    /// Gets a gate that is never open.
    /// </summary>
    public static ProjectionWatchGate Closed { get; } = new(TimeProvider.System);

    /// <summary>
    /// Gets a value indicating whether the projection is currently watched.
    /// </summary>
    public bool IsOpen => Volatile.Read(ref _openUntil) is var until && until > 0 && until > _timeProvider.GetTimestamp();

    /// <summary>
    /// Gets a value indicating whether the gate was explicitly closed and not opened since. True only after <see cref="Close"/> and before
    /// the next <see cref="Open"/>; a lapsed or never-set gate is unknown, not closed.
    /// </summary>
    public bool IsKnownClosed => Volatile.Read(ref _openUntil) == KnownClosedMarker;

    /// <summary>
    /// Opens the gate for the given period, replacing any earlier one.
    /// </summary>
    /// <param name="timeToLive">How long the gate stays open unless it is renewed.</param>
    public void Open(TimeSpan timeToLive)
    {
        if (this == Closed)
        {
            return;
        }

        var ticks = (long)(timeToLive.TotalSeconds * _timeProvider.TimestampFrequency);
        var now = _timeProvider.GetTimestamp();
        Volatile.Write(ref _lastOpened, now);
        Volatile.Write(ref _openUntil, now + ticks);
    }

    /// <summary>
    /// Closes the gate.
    /// </summary>
    /// <remarks>
    /// A close arriving shortly after an open is ambiguous: it may be a delayed close from a previous watching activation that was
    /// replaced, and the watch state carries no ordering between activations. Such a close leaves the gate unknown rather than known
    /// closed, so updates keep being notified until the next open renews the watch.
    /// </remarks>
    public void Close()
    {
        if (this == Closed)
        {
            return;
        }

        var lastOpened = Volatile.Read(ref _lastOpened);
        var closedSoonAfterOpen = lastOpened != 0 && _timeProvider.GetElapsedTime(lastOpened, _timeProvider.GetTimestamp()).TotalSeconds < CloseGraceSeconds;
        Volatile.Write(ref _openUntil, closedSoonAfterOpen ? 0 : KnownClosedMarker);
    }
}
