// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Configures how the client paces local reactor and reducer stream starts on a connection.
/// </summary>
/// <remarks>These settings do not limit outstanding registrations on the kernel.</remarks>
public class ObserverStartPacingOptions
{
    /// <summary>
    /// Gets or sets the maximum number of concurrent start windows. Zero disables pacing.
    /// </summary>
    public int MaxConcurrentStarts { get; set; } = 16;

    /// <summary>
    /// Gets or sets the time to hold a start slot after subscribing if the stream stays open without delivering.
    /// </summary>
    public TimeSpan StartSettleTime { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets or sets the maximum random delay before admitting a start that had to queue.
    /// </summary>
    public TimeSpan MaxStartJitter { get; set; } = TimeSpan.FromMilliseconds(250);
}
