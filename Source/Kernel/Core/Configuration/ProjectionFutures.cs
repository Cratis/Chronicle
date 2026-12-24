// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the parking and re-admission settings for projection futures.
/// </summary>
public class ProjectionFutures
{
    /// <summary>
    /// Gets a value indicating whether the kernel parks futures. Parking also needs every silo to run a release that supports it.
    /// </summary>
    public bool ParkingEnabled { get; init; }

    /// <summary>
    /// Gets the minimum age at which a failed retry can park a future.
    /// </summary>
    public TimeSpan ParkAge { get; init; } = TimeSpan.FromHours(24);

    /// <summary>
    /// Gets the maximum number of futures kept pending while parking is active.
    /// </summary>
    public int PendingCap { get; init; } = 1_000;

    /// <summary>
    /// Gets the interval between checks for futures re-admitted by another caller.
    /// </summary>
    public TimeSpan ReprobeInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the maximum number of futures parked or re-admitted per batch.
    /// </summary>
    public int ReadmitBatchSize { get; init; } = 100;
}
