// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Proposed settings with evidence provenance. Missing measurements do not create a proposed deadline or margin.
/// </summary>
internal static class CalibrationCriteria
{
    static readonly string[] _timings = ["registration-wave", "initial-marker", "survivor-registration", "survivor-marker", "recovery", "recovery-marker"];

    /// <summary>Derives proposed settings from measured timing and memory peaks and the input workload.</summary>
    /// <param name="options">The run settings and headroom factor.</param>
    /// <param name="metrics">The measured baseline.</param>
    /// <returns>The evidence-backed proposal, not a verdict.</returns>
    internal static Dictionary<string, ProposedCalibrationValue> Propose(CalibrationOptions options, IReadOnlyDictionary<string, CalibrationDistribution> metrics)
    {
        const string peakSource = "kernels.memoryUsageBytes.max";
        var peak = metrics.GetValueOrDefault("kernels.memoryUsageBytes")?.Max;
        var criteria = new Dictionary<string, ProposedCalibrationValue>(StringComparer.Ordinal)
        {
            ["cohortSize"] = new(options.CohortSize, "options.cohortSize"),
            ["eventsPerSecond"] = new(options.EventsPerSecond, "options.eventsPerSecond (target)"),
            ["perContainerMemoryLimitBytes"] = new(options.MemoryLimitBytes, "options.memoryLimitBytes"),
            ["observedFreeKernelMarginBytes"] = new(options.MemoryLimitBytes - peak, $"options.memoryLimitBytes - {peakSource}"),
            ["requiredFreeKernelMarginBytes"] = new(peak is double measured ? Math.Ceiling(measured * (options.Headroom - 1)) : null, $"ceil({peakSource} × (headroom - 1))")
        };
        foreach (var timing in _timings)
        {
            var metric = $"{timing}.elapsedMs";
            if (metrics.TryGetValue(metric, out var distribution))
            {
                criteria[$"{timing}DeadlineMs"] = new(distribution.P95 * options.Headroom, $"{metric}.p95 × headroom");
            }
        }
        return criteria;
    }
}
