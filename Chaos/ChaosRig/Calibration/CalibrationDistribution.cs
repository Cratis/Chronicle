// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// A distribution of observed values using nearest-rank percentiles.
/// </summary>
/// <param name="Count">The number of observations.</param>
/// <param name="Mean">The arithmetic mean, or null without observations.</param>
/// <param name="P50">The median rank, or null without observations.</param>
/// <param name="P95">The 95th percentile rank, or null without observations.</param>
/// <param name="Max">The observed maximum, or null without observations.</param>
internal sealed record CalibrationDistribution(int Count, double? Mean, double? P50, double? P95, double? Max)
{
    /// <summary>Summarizes a set of observations, excluding absent values.</summary>
    /// <param name="observations">The observations, where null means unmeasured.</param>
    /// <returns>The observation count and summary statistics.</returns>
    internal static CalibrationDistribution Summarize(IEnumerable<double?> observations)
    {
        var values = observations.OfType<double>().Order().ToArray();
        return values.Length == 0
            ? new(0, null, null, null, null)
            : new(values.Length, values.Average(), values[(int)Math.Ceiling(values.Length * .50) - 1], values[(int)Math.Ceiling(values.Length * .95) - 1], values[^1]);
    }
}
