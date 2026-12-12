// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.Json;
using Cratis.Chronicle.Benchmarks.Shape;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Writes the shape measurements for humans and automation.</summary>
internal static class ShapeLoadReport
{
    static readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    /// <summary>Writes a report pair for one provider.</summary>
    /// <param name="directory">The provider output directory.</param>
    /// <param name="plan">The selected limits.</param>
    /// <param name="catalog">The shape catalog.</param>
    /// <param name="load">The advisory machine load at the start.</param>
    /// <param name="result">The provider load result.</param>
    /// <returns>A task representing the writes.</returns>
    public static async Task Write(string directory, ShapeLoadPlan plan, ShapeCatalog catalog, LoadReading load, ShapeLoadResult result)
    {
        var extrapolatedBytes = result.BytesPerEvent * plan.UncappedTotalEvents;
        var report = new
        {
            Profile = plan.Profile.Name,
            CatalogDigest = catalog.Digest,
            Seed = ShapeEvents.DefaultSeed,
            Caps = new { plan.Namespaces, plan.EventsPerNamespace },
            plan.Capped,
            plan.EstimatedPayloadBytes,
            LoadAtStart = new
            {
                OneMinute = LoadValue(load.OneMinute),
                FiveMinutes = LoadValue(load.FiveMinute),
                FifteenMinutes = LoadValue(load.FifteenMinute)
            },
            TimingsAdvisory = true,
            result.Namespaces,
            Totals = new
            {
                Namespaces = result.Namespaces.Count,
                result.Events,
                result.ContentBytes,
                result.NamedTags,
                result.DataBytes,
                result.IndexBytes,
                result.MeasuredBytes,
                result.BytesPerEvent,
                result.ElapsedSeconds,
                result.EventsPerSecond
            },
            plan.UncappedTotalEvents,
            ExtrapolatedUncappedBytes = extrapolatedBytes
        };
        await File.WriteAllTextAsync(Path.Combine(directory, "shape-load.json"), JsonSerializer.Serialize(report, _json));

        var text = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"# {plan.Profile.Name} shape load")
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Catalog digest: `{catalog.Digest}`; seed: {ShapeEvents.DefaultSeed}; capped: `{(plan.Capped ? "true" : "false")}`.")
            .AppendLine(CultureInfo.InvariantCulture, $"Selected {plan.Namespaces} namespaces × {plan.EventsPerNamespace} events per namespace; estimated payload {plan.EstimatedPayloadBytes:N0} bytes.")
            .AppendLine(CultureInfo.InvariantCulture, $"Timings are advisory (load at start, 1/5/15 min: {load.OneMinute:0.00}/{load.FiveMinute:0.00}/{load.FifteenMinute:0.00}).")
            .AppendLine()
            .AppendLine("| Namespace | Location | Events | Tail | Content bytes | Named tags | Data bytes | Index bytes | Bytes/event | Elapsed (s) | Events/s | Digest |")
            .AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|");
        foreach (var item in result.Namespaces)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"| {item.Namespace} | `{item.Location}` | {item.Events} | {item.Tail} | {item.ContentBytes} | {item.NamedTags} | {item.DataBytes} | {IndexBytes(item.IndexBytes)} | {item.BytesPerEvent:0.00} | {item.ElapsedSeconds:0.00} | {item.EventsPerSecond:0.00} | `{item.Digest}` |");
        }

        text.AppendLine(CultureInfo.InvariantCulture, $"| **Total** | | {result.Events} | | {result.ContentBytes} | {result.NamedTags} | {result.DataBytes} | {IndexBytes(result.IndexBytes)} | {result.BytesPerEvent:0.00} | {result.ElapsedSeconds:0.00} | {result.EventsPerSecond:0.00} | |")
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Size source: {string.Join("; ", result.Namespaces.Select(item => item.SizeSource).Distinct())}.")
            .AppendLine(CultureInfo.InvariantCulture, $"Measured {result.BytesPerEvent:0.00} bytes/event × {plan.UncappedTotalEvents:N0} events ≈ {extrapolatedBytes / 1_000_000_000d:0.00} GB for an uncapped `{plan.Profile.Name}` load.");
        await File.WriteAllTextAsync(Path.Combine(directory, "shape-load.md"), text.ToString());
    }

    static double? LoadValue(double load) => double.IsFinite(load) ? load : null;

    static string IndexBytes(long bytes) => bytes < 0 ? "not available" : bytes.ToString(CultureInfo.InvariantCulture);
}
