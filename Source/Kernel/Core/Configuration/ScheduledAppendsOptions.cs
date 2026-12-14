// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the configuration of scheduled appends, events the kernel appends at a due time.
/// </summary>
public class ScheduledAppendsOptions
{
    /// <summary>
    /// Gets the number of refused deliveries after which a scheduled append is marked failed.
    /// </summary>
    public int MaxAttempts { get; init; } = 10;

    /// <summary>
    /// Gets the delay in seconds before the first retry of a refused delivery.
    /// </summary>
    public int BackoffDelay { get; init; } = 1;

    /// <summary>
    /// Gets the factor the retry delay grows by after each refusal.
    /// </summary>
    public float ExponentialBackoffDelayFactor { get; init; } = 2;

    /// <summary>
    /// Gets the longest retry delay in seconds.
    /// </summary>
    public int MaximumBackoffDelay { get; init; } = 600;

    /// <summary>
    /// Gets the number of seconds a delivery may take before another activation may claim the schedule again.
    /// </summary>
    public int LeaseSeconds { get; init; } = 60;

    /// <summary>
    /// Gets the number of schedules delivered in one pass.
    /// </summary>
    public int BatchSize { get; init; } = 100;

    /// <summary>
    /// Gets the number of days delivered, cancelled and failed schedules are kept before they are purged.
    /// </summary>
    public int RetentionDays { get; init; } = 30;
}
