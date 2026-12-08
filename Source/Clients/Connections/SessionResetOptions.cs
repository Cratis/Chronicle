// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Controls observer-reported session resets on the built-in connection.
/// </summary>
public class SessionResetOptions
{
    /// <summary>
    /// Whether a lasting connection refusal requests a reset by default.
    /// </summary>
    public const bool DefaultResetOnLastingRefusal = true;

    /// <summary>
    /// The minimum supported span of a lasting refusal.
    /// </summary>
    public static readonly TimeSpan MinimumRefusalThreshold = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The default span of recent refusal reports needed to recognize a lasting refusal.
    /// </summary>
    public static readonly TimeSpan DefaultRefusalThreshold = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The default first pacing interval, before jitter.
    /// </summary>
    public static readonly TimeSpan DefaultInitialInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The default pacing interval ceiling, before jitter.
    /// </summary>
    public static readonly TimeSpan DefaultMaximumInterval = TimeSpan.FromMinutes(30);

    TimeSpan _refusalThreshold = DefaultRefusalThreshold;

    /// <summary>
    /// Gets or sets whether a lasting refusal requests a reset. Defaults to true; when false, a lasting refusal is only logged.
    /// </summary>
    public bool ResetOnLastingRefusal { get; set; } = DefaultResetOnLastingRefusal;

    /// <summary>
    /// Gets or sets the span of recent refusal reports needed to recognize a lasting refusal.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The threshold is below the supported minimum.</exception>
    public TimeSpan RefusalThreshold
    {
        get => _refusalThreshold;
        set => _refusalThreshold = value >= MinimumRefusalThreshold ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the first pacing interval, before jitter, after the first reset is requested. Must be positive.
    /// </summary>
    public TimeSpan InitialInterval { get; set; } = DefaultInitialInterval;

    /// <summary>
    /// Gets or sets the pacing interval ceiling, before jitter. Must be at least the initial interval.
    /// </summary>
    public TimeSpan MaximumInterval { get; set; } = DefaultMaximumInterval;
}
