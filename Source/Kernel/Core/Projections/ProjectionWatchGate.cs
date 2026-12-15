// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Kernel infrastructure: an open gate lets a projection notify watchers without asking the notifier first.
/// A gate that is not open proves nothing; ask the notifier before skipping work. Checking the gate does not
/// allocate, lock or call a grain.
/// </summary>
/// <param name="timeProvider">The <see cref="TimeProvider"/> the open period is measured with.</param>
/// <remarks>
/// The gate is opened for a limited time and has to be renewed; a watcher that disappears without being noticed
/// therefore only costs a little extra work until the gate lapses.
/// </remarks>
public sealed class ProjectionWatchGate(TimeProvider timeProvider)
{
    readonly TimeProvider _timeProvider = timeProvider;
    long _openUntil;

    /// <summary>
    /// Gets a gate that is never open.
    /// </summary>
    public static ProjectionWatchGate Closed { get; } = new(TimeProvider.System);

    /// <summary>
    /// Gets a value indicating whether to treat the projection as watched without asking the notifier.
    /// </summary>
    public bool IsOpen => Volatile.Read(ref _openUntil) is var until && until != 0 && until > _timeProvider.GetTimestamp();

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
        Volatile.Write(ref _openUntil, _timeProvider.GetTimestamp() + ticks);
    }

    /// <summary>
    /// Closes the gate.
    /// </summary>
    public void Close() => Volatile.Write(ref _openUntil, 0);
}
