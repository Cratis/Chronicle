// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Writes the calibration evidence and proposed criteria, without a verdict.
/// </summary>
internal static class CalibrationOutput
{
    static readonly JsonSerializerOptions _json = new(JsonSerializerOptions.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter<ObserverRunningState>() }
    };

    /// <summary>Writes the timeline, summary and proposal for a completed observation window.</summary>
    /// <param name="output">The output directory.</param>
    /// <param name="runId">The run label.</param>
    /// <param name="options">The scenario options.</param>
    /// <param name="timeline">The phases and fault evidence.</param>
    /// <param name="samples">The periodic sample records.</param>
    /// <param name="cancellation">The run cancellation token.</param>
    /// <returns>The output task.</returns>
    internal static async Task Save(string output, string runId, CalibrationOptions options, CalibrationTimeline timeline, IReadOnlyList<CalibrationSample> samples, CancellationToken cancellation)
    {
        var metrics = CalibrationBaseline.Summarize(samples, timeline.Measurements);
        await SaveJson(output, "timeline.json", new { runId, options, phases = timeline.Measurements.OrderBy(phase => phase.StartedAt), timeline.Lifecycle }, cancellation);
        await SaveJson(output, "baseline.json", new { runId, options.Scenario, metrics }, cancellation);
        await SaveJson(output, "proposed-criteria.json", new { runId, options.Headroom, criteria = CalibrationCriteria.Propose(options, metrics) }, cancellation);
        await File.WriteAllLinesAsync(Path.Combine(output, "report.md"), Report(runId, options, timeline, metrics), cancellation);
    }

    /// <summary>Writes the last activity snapshot and reports the failure counts for a timed-out phase.</summary>
    /// <param name="output">The output directory.</param>
    /// <param name="phase">The timed-out phase.</param>
    /// <param name="snapshot">The last snapshot of the reactor cohort.</param>
    /// <param name="cancellation">The run cancellation token, independent of the phase deadline.</param>
    /// <returns>The diagnostic output task.</returns>
    internal static async Task SaveDiagnostics(string output, string phase, IReadOnlyList<CalibrationReactorActivity> snapshot, CancellationToken cancellation)
    {
        await SaveJson(output, $"diagnostics-{phase}.json", snapshot, cancellation);
        foreach (var check in snapshot.Select(activity => activity.Reason).OfType<string>().GroupBy(reason => reason, StringComparer.Ordinal))
        {
            Console.WriteLine($"CALIBRATION {phase} {check.Key}: {check.Count()}");
        }
    }

    /// <summary>Writes the per-reactor evidence for a marker that was not handled by every reactor.</summary>
    /// <param name="output">The run output directory.</param>
    /// <param name="phase">The marker phase.</param>
    /// <param name="diagnostics">The marker diagnostics.</param>
    /// <param name="cancellation">The run cancellation token.</param>
    /// <returns>The write task.</returns>
    internal static async Task SaveMarkerDiagnostics(string output, string phase, CalibrationMarkerDiagnostics diagnostics, CancellationToken cancellation)
    {
        await SaveJson(output, $"diagnostics-{phase}.json", diagnostics, cancellation);
        Console.WriteLine($"CALIBRATION {phase} appended={diagnostics.Appended} missed: [{string.Join(", ", diagnostics.Missed)}]");
        foreach (var check in diagnostics.Reactors.Where(reactor => !reactor.Handled).Select(reactor => reactor.Activity is { } activity ? activity.Reason ?? "active-but-unhandled" : "no-reading").GroupBy(reason => reason, StringComparer.Ordinal))
        {
            Console.WriteLine($"CALIBRATION {phase} missed {check.Key}: {check.Count()}");
        }
    }

    static Task SaveJson(string output, string file, object value, CancellationToken cancellation) =>
        File.WriteAllTextAsync(Path.Combine(output, file), JsonSerializer.Serialize(value, _json), cancellation);

    static IEnumerable<string> Report(string runId, CalibrationOptions options, CalibrationTimeline timeline, Dictionary<string, CalibrationDistribution> metrics)
    {
        yield return $"# Calibration: {options.Scenario}";
        yield return string.Empty;
        yield return $"Run `{runId}`: {options.CohortSize} client applications, target {options.EventsPerSecond} append attempts/s, {options.MemoryLimitBytes} bytes per kernel and MongoDB container.";
        yield return "The input is paced, not guaranteed throughput during an outage. Markers use their own event source and must be handled by each reactor.";
        yield return "Memory is raw Docker container usage, including cache. No managed-heap series: this topology does not expose a managed-heap reading.";
        yield return "These are measurements, not a verdict. `not reached` phases and missing readings do not contribute a value to percentiles or deadlines.";
        if (options.Scenario == "one-silo" && timeline.Lifecycle.Count == 0)
        {
            yield return "The planned stop was not attempted because the healthy wave or first marker was not reached.";
        }
        yield return string.Empty;
        yield return "| Phase | Outcome | Elapsed (ms) |";
        yield return "| --- | --- | ---: |";
        foreach (var phase in timeline.Measurements.OrderBy(phase => phase.StartedAt))
        {
            yield return $"| {phase.Name} | {phase.Outcome} | {Format(phase.ElapsedMs)} |";
        }
        yield return string.Empty;
        yield return "## Sample distributions";
        yield return string.Empty;
        yield return "The mean of each readiness share series is the fraction of ticks with that status. `Unclassified` includes probe failures. Readiness latency uses completed probes only. Percentiles use nearest rank.";
        yield return string.Empty;
        yield return "| Metric | Count | Mean | p50 | p95 | Max |";
        yield return "| --- | ---: | ---: | ---: | ---: | ---: |";
        foreach (var (name, values) in metrics.Where(entry => !entry.Key.EndsWith(".elapsedMs", StringComparison.Ordinal)))
        {
            yield return $"| {name} | {values.Count} | {Format(values.Mean)} | {Format(values.P50)} | {Format(values.P95)} | {Format(values.Max)} |";
        }
        yield return string.Empty;
        yield return "See `samples.jsonl` for individual probes, `timeline.json` for timestamps and container lifecycle evidence, and `proposed-criteria.json` for the headroom calculations.";
    }

    static string Format(double? value) => value?.ToString("0.###", CultureInfo.InvariantCulture) ?? "—";
}
