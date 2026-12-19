// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A timed calibration phase. A censored observation has no measured duration.
/// </summary>
/// <param name="Name">The phase name.</param>
/// <param name="StartedAt">The UTC start time.</param>
/// <param name="FinishedAt">The UTC time the phase stopped being observed.</param>
/// <param name="Outcome">Whether the requested observation was reached.</param>
/// <param name="ElapsedMs">The observed duration, if reached.</param>
internal sealed record CalibrationMeasurement(string Name, DateTimeOffset StartedAt, DateTimeOffset FinishedAt, string Outcome, double? ElapsedMs)
{
    /// <summary>
    /// Observes a phase until success or the supplied measurement deadline. External cancellation still propagates.
    /// </summary>
    /// <param name="name">The phase name.</param>
    /// <param name="observe">The operation whose completion satisfies the phase.</param>
    /// <param name="deadline">The phase cancellation token.</param>
    /// <param name="cancellation">The cancellation token for the whole command.</param>
    /// <returns>The recorded observation.</returns>
    internal static async Task<CalibrationMeasurement> Observe(string name, Func<CancellationToken, Task> observe, CancellationToken deadline, CancellationToken cancellation)
    {
        var startedAt = DateTimeOffset.UtcNow;
        var started = Stopwatch.GetTimestamp();
        try
        {
            deadline.ThrowIfCancellationRequested();
            await observe(deadline);
            deadline.ThrowIfCancellationRequested();
            return new(name, startedAt, DateTimeOffset.UtcNow, "reached", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellation.IsCancellationRequested)
        {
            return new(name, startedAt, DateTimeOffset.UtcNow, "not reached", null);
        }
    }
}
