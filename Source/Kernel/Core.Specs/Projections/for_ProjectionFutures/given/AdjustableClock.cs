// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.given;

/// <summary>
/// A <see cref="TimeProvider"/> whose time and timestamp only move when a specification advances them.
/// </summary>
public sealed class AdjustableClock : TimeProvider
{
    DateTimeOffset _now = FuturesTelemetry.Now;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => _now;

    /// <inheritdoc/>
    public override long GetTimestamp() => _now.UtcTicks;

    /// <summary>
    /// Moves time forward.
    /// </summary>
    /// <param name="by">How far to move it.</param>
    public void Advance(TimeSpan by) => _now += by;
}
