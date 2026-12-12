// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Writes full plan evidence and a cross-provider audit matrix.</summary>
internal static class ExplainReport
{
    static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    /// <summary>Writes one provider's evidence.</summary>
    /// <param name="directory">The provider output directory.</param>
    /// <param name="result">The completed observations.</param>
    /// <returns>The report-writing task.</returns>
    internal static async Task Write(string directory, ExplainResult result)
    {
        var envelope = new
        {
            result.Provider,
            result.Location,
            result.LogicalPayloadBytes,
            result.Candidates,
            result.Controls,
            result.Stats.IndexSizes,
            result.Stats.TotalIndexBytes,
            result.Stats.Relations,
            result.Stats.Note,
            result.StateRestored
        };
        await File.WriteAllTextAsync(Path.Combine(directory, "explain.json"), JsonSerializer.Serialize(envelope, _json));
        var lines = new List<string>
        {
            $"# Index explain: {StorageProviderNames.NameOf(result.Provider)}", string.Empty,
            $"Target: `{result.Location}`. Index state restored: **{result.StateRestored}**.",
            $"Logical event-content bytes loaded: {Format(result.LogicalPayloadBytes)} (excludes metadata).", result.Stats.Note, string.Empty,
            "| Relation | Logical data bytes | Physical data bytes | Total bytes |", "| --- | ---: | ---: | ---: |"
        };
        lines.AddRange(result.Stats.Relations.Select(row => $"| {row.Name} | {Format(row.LogicalBytes, "not exposed")} | {Format(row.PhysicalBytes)} | {Format(row.TotalBytes)} |"));
        lines.AddRange([string.Empty, "## Index sizes", string.Empty]);
        if (result.Stats.TotalIndexBytes is { } totalIndexBytes) lines.Add($"Total index bytes: {Format(totalIndexBytes)}.");
        if (result.Stats.IndexSizes is { } sizes)
        {
            lines.AddRange(sizes.OrderBy(row => row.Key, StringComparer.Ordinal).Select(row => $"- `{row.Key}`: {Format(row.Value)} bytes"));
        }
        else
        {
            lines.Add("Not available.");
        }

        foreach (var candidate in result.Candidates)
        {
            lines.AddRange([string.Empty, $"## {candidate.Id} — {candidate.Name}", string.Empty,
                $"Status: {candidate.Status}. Candidate bytes: {Format(candidate.SizeBytes)}. {candidate.Note}"]);
            if (candidate.UsageDelta is { } usage)
            {
                var deltas = candidate.IndexNames.Where(usage.ContainsKey).Select(name => $"{name}: {string.Join(", ", usage[name].Select(stat => $"{stat.Key} {Format(stat.Value)}"))}");
                lines.Add($"Candidate usage Δ (unavailable/reset counters omitted): {string.Join("; ", deltas)}");
            }
            AddShapes(lines, candidate.Shapes, candidate);
        }
        lines.AddRange([string.Empty, "## Controls"]);
        AddShapes(lines, result.Controls);
        await File.WriteAllLinesAsync(Path.Combine(directory, "explain.md"), lines);
    }

    /// <summary>Writes all audit rows across the measured providers.</summary>
    /// <param name="directory">The run output directory.</param>
    /// <param name="plan">The capped load plan.</param>
    /// <param name="results">The measured providers.</param>
    /// <returns>The report-writing task.</returns>
    internal static Task WriteCombined(string directory, ShapeLoadPlan plan, IReadOnlyDictionary<StorageProvider, ExplainResult> results)
    {
        var lines = new List<string>
        {
            "# #6562 index evidence", string.Empty,
            $"Capped {plan.Profile.Name}: plans, not production timings.", string.Empty,
            "| Candidate | Mongo | PostgreSQL | SQLite | SQL Server (CI) |",
            "| --- | --- | --- | --- | --- |"
        };
        foreach (var candidate in IndexCandidates.All)
        {
            var cells = new[] { StorageProvider.Mongo, StorageProvider.PostgreSql, StorageProvider.Sqlite, StorageProvider.SqlServer }
                .Select(provider => CellForProvider(provider, candidate.Id, results));
            lines.Add($"| {candidate.Id} {candidate.Name} | {string.Join(" | ", cells)} |");
        }
        lines.AddRange([string.Empty, $"This is evidence, not a decision. Loaded {plan.Namespaces} namespaces × {plan.EventsPerNamespace} events; examined the first namespace only.",
            "Timing is advisory: a single run on a laptop. SQLite reports planner text and five EXPLAIN wall-time samples, not examined rows.",
            "Synthetic JSON compresses under PostgreSQL TOAST and WiredTiger (snappy/zstd). The 4a PostgreSQL fixture compressed about 8×; do not assume the same ratio for every provider. Physical sizes understate real-world payload cost; compare logical sizes.",
            "PostgreSQL `pg_table_size` includes TOAST. MongoDB reports physical `storageSize` after a checkpoint, next to logical `size`.",
            "A2 measures a PostgreSQL lower-bound proxy, not a tag table. A4 tests a fixture without the backfill, not whether deployed databases lack the backfill. D5 append timings do not measure the savings from dropping an index."]);
        foreach (var result in results.Values)
        {
            var relation = result.Stats.Relations.Count == 0 ? null : result.Stats.Relations[0];
            var logical = relation?.LogicalBytes is { } logicalBytes ? $"{Format(logicalBytes)} bytes" : "not exposed";
            var physical = relation?.PhysicalBytes is { } physicalBytes ? $"{Format(physicalBytes)} bytes" : "not available";
            lines.Add($"- {StorageProviderNames.NameOf(result.Provider)}: logical payload {Format(result.LogicalPayloadBytes)} bytes; logical table/collection data: {logical}; physical data: {physical}; state restored: {result.StateRestored}.");
        }
        return File.WriteAllLinesAsync(Path.Combine(directory, "explain-6562.md"), lines);
    }

    /// <summary>Formats a combined report cell without merging evidence from distinct shapes.</summary>
    /// <param name="candidate">The provider's candidate evidence.</param>
    /// <returns>A shape-labelled evidence summary.</returns>
    internal static string Cell(CandidateEvidence candidate)
    {
        if (!candidate.Applicable) return $"n/a ({Escape(candidate.Note ?? "not applicable")})";
        if (candidate.Status == "append-only")
        {
            var ops = candidate.UsageDelta?.GetValueOrDefault("subject_index")?.GetValueOrDefault("ops");
            return $"no reader; ops Δ {Format(ops)}; {Format(candidate.SizeBytes)} B; append A/B";
        }
        if (candidate.Shapes.Count == 0) return candidate.Status;
        return string.Join("; ", candidate.Shapes.Select(shape => Escape($"{shape.Shape}: {ShapeVerdict(shape, candidate)}{ComparisonDetails(shape)}")));
    }

    static string CellForProvider(StorageProvider provider, string candidate, IReadOnlyDictionary<StorageProvider, ExplainResult> results)
    {
        if (results.TryGetValue(provider, out var result)) return Cell(result.Candidates.Single(row => row.Id == candidate));
        return provider == StorageProvider.SqlServer ? "n/a (CI only)" : "n/a (not measured)";
    }

    static string ShapeVerdict(ShapeComparison shape, CandidateEvidence? candidate) => (shape.Status, candidate) switch
    {
        ("compared", not null) => Verdict(shape.Before!, shape.After!, candidate.IndexNames, candidate.Kind == CandidateKind.Drop || candidate.Id == "A4"),
        ("baseline-only", _) => "baseline only",
        _ => shape.Status
    };

    static string Verdict(PlanEvidence before, PlanEvidence after, string[] candidateIndexes, bool removing)
    {
        if (!PlanChanged(before, after))
            return !removing && !after.Indexes.Intersect(candidateIndexes, StringComparer.Ordinal).Any() ? "not chosen; no plan change" : "no plan change";
        if (removing && FullScan(after) && !FullScan(before)) return $"plan regresses to {FullScanName(after)}{Ratio(after, before, "×")}";
        if (!removing && after.Indexes.Intersect(candidateIndexes, StringComparer.Ordinal).Any()) return $"candidate chosen{Ratio(before, after, "÷")}";
        return removing ? "plan changed" : "not chosen (plan changed)";
    }

    static bool PlanChanged(PlanEvidence before, PlanEvidence after) => before.Scan != after.Scan || !before.Indexes.SequenceEqual(after.Indexes);

    static string ComparisonDetails(ShapeComparison shape)
    {
        var details = new List<string>();
        if (shape is { Before: { } before, After: { } after } && PlanChanged(before, after))
            details.Add($"{DescribeAccess(before)} → {DescribeAccess(after)}");
        AddExamined(details, "keys", shape.Before?.ExaminedKeys, shape.After?.ExaminedKeys);
        AddExamined(details, "rows/docs", shape.Before?.ExaminedRows, shape.After?.ExaminedRows);
        return details.Count == 0 ? string.Empty : $" ({string.Join(", ", details)})";
    }

    static void AddExamined(List<string> details, string unit, long? before, long? after)
    {
        if (after is not null) details.Add($"{unit} examined {Format(before)} → {Format(after)}");
        else if (before is not null) details.Add($"{unit} examined {Format(before)}");
    }

    static string DescribeAccess(PlanEvidence plan) => $"{plan.Scan} [{(plan.Indexes.Length == 0 ? "no named index" : string.Join(", ", plan.Indexes))}]";

    static void AddShapes(List<string> lines, IReadOnlyList<ShapeComparison> shapes, CandidateEvidence? candidate = null)
    {
        if (shapes.Count == 0) return;
        lines.AddRange([string.Empty, "| Shape | Before | After | Δ examined rows/docs | Verdict / note |", "| --- | --- | --- | ---: | --- |"]);
        foreach (var shape in shapes)
        {
            var verdict = ShapeVerdict(shape, candidate);
            var note = shape.Note is null ? verdict : $"{verdict}: {shape.Note}";
            lines.Add($"| {shape.Shape} | {Describe(shape.Before)} | {Describe(shape.After)} | {Format(shape.After?.ExaminedRows - shape.Before?.ExaminedRows)} | {Escape(note)} |");
        }
    }

    static string Describe(PlanEvidence? plan) => plan is null
        ? "—"
        : $"{plan.Scan}; {(plan.Indexes.Length == 0 ? "no named index" : string.Join(", ", plan.Indexes))}; keys/docs {Format(plan.ExaminedKeys)}/{Format(plan.ExaminedRows)}; buffers/reads {Format(plan.Buffers)}; rows {Format(plan.ReturnedRows)}; {plan.ElapsedMilliseconds?.ToString("0.###", CultureInfo.InvariantCulture) ?? "—"} ms";

    static bool FullScan(PlanEvidence plan) => plan.Scan.Contains("COLLSCAN", StringComparison.Ordinal) || plan.Scan.Contains("Seq Scan", StringComparison.Ordinal);

    static string FullScanName(PlanEvidence plan) => plan.Scan.Contains("COLLSCAN", StringComparison.Ordinal) ? "COLLSCAN" : "Seq Scan";

    static string Ratio(PlanEvidence numerator, PlanEvidence denominator, string symbol) => numerator.ExaminedRows is > 0 && denominator.ExaminedRows is > 0
        ? string.Create(CultureInfo.InvariantCulture, $" (examined {symbol}{(double)numerator.ExaminedRows.Value / denominator.ExaminedRows.Value:0.##})")
        : string.Empty;

    static string Format(long? value, string missing = "—") => value?.ToString("N0", CultureInfo.InvariantCulture) ?? missing;

    static string Escape(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}
