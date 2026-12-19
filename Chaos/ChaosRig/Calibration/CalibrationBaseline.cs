// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Summarizes comparable calibration measurements without treating absent readings as zeroes.
/// </summary>
internal static class CalibrationBaseline
{
    /// <summary>Builds distributions for the scenario phases and per-kernel sample streams.</summary>
    /// <param name="samples">The readiness and memory samples.</param>
    /// <param name="phases">The phase measurements.</param>
    /// <returns>The metrics indexed by their stable evidence names.</returns>
    internal static Dictionary<string, CalibrationDistribution> Summarize(IEnumerable<CalibrationSample> samples, IEnumerable<CalibrationMeasurement> phases)
    {
        var readings = samples.ToArray();
        var metrics = new Dictionary<string, CalibrationDistribution>(StringComparer.Ordinal)
        {
            ["kernels.memoryUsageBytes"] = CalibrationDistribution.Summarize(readings.Select(sample => (double?)sample.Memory.UsageBytes))
        };
        foreach (var group in readings.GroupBy(sample => sample.Kernel))
        {
            SummarizeSamples(metrics, group.Key, group);
            foreach (var phase in group.GroupBy(sample => sample.Phase))
            {
                SummarizeSamples(metrics, $"{group.Key}.{phase.Key}", phase);
            }
        }
        foreach (var phase in phases.GroupBy(phase => phase.Name))
        {
            metrics[$"{phase.Key}.elapsedMs"] = CalibrationDistribution.Summarize(phase.Select(item => item.ElapsedMs));
        }

        return metrics;
    }

    static void SummarizeSamples(Dictionary<string, CalibrationDistribution> metrics, string prefix, IEnumerable<CalibrationSample> samples)
    {
        var readings = samples.ToArray();
        foreach (var status in new[] { "Healthy", "Degraded", "Unhealthy", "Unclassified" })
        {
            // The mean of these binary observations is the share of sample ticks in this health state.
            metrics[$"{prefix}.readyShare.{status}"] = CalibrationDistribution.Summarize(readings.Select(sample => (double?)(ReadyStatus(sample.Ready) == status ? 1 : 0)));
        }
        metrics[$"{prefix}.readyLatencyMs"] = CalibrationDistribution.Summarize(readings.Select(sample => sample.Ready.Error is null ? sample.Ready.LatencyMs : (double?)null));
        metrics[$"{prefix}.memoryUsageBytes"] = CalibrationDistribution.Summarize(readings.Select(sample => (double?)sample.Memory.UsageBytes));
        metrics[$"{prefix}.memoryLimitBytes"] = CalibrationDistribution.Summarize(readings.Select(sample => (double?)sample.Memory.LimitBytes));
        metrics[$"{prefix}.memoryFractionOfLimit"] = CalibrationDistribution.Summarize(readings.Select(MemoryFraction));
    }

    static double? MemoryFraction(CalibrationSample sample) =>
        sample.Memory is { UsageBytes: ulong usage, LimitBytes: > 0 and ulong limit } ? (double)usage / limit : null;

    static string ReadyStatus(ReadyReading ready) => ready.FirstLine switch
    {
        "Healthy" => "Healthy",
        "Degraded" => "Degraded",
        "Unhealthy" => "Unhealthy",
        _ => "Unclassified"
    };
}
