// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Evaluates the audit rows against a loaded provider fixture.</summary>
/// <param name="provider">The fixture engine.</param>
/// <param name="target">The observed target.</param>
/// <param name="session">Its explain adapter.</param>
/// <param name="sample">Known query values from the loaded prefix.</param>
/// <param name="directory">The provider output directory.</param>
internal sealed class ShapeExplain(StorageProvider provider, ShapeTarget target, IShapeExplainSession session, ShapeSample sample, string directory)
{
    /// <summary>Measures the first namespace and verifies all loaded target indexes.</summary>
    /// <param name="provider">The fixture engine.</param>
    /// <param name="host">The host that owns the fixture.</param>
    /// <param name="result">The completed shape load.</param>
    /// <param name="catalog">The loaded shape catalogue.</param>
    /// <param name="plan">The loading bounds.</param>
    /// <param name="directory">The provider output directory.</param>
    /// <returns>Evidence and the restoration result.</returns>
    internal static async Task<ExplainResult> Run(StorageProvider provider, IShapeExplainHost host, ShapeLoadResult result, ShapeCatalog catalog, ShapeLoadPlan plan, string directory)
    {
        var target = result.Targets[0];
        var sample = ShapeSample.From(catalog, plan.NamespaceIndexes[0], plan.EventsPerNamespace);
        var sessions = result.Targets.Select(host.OpenExplain).ToArray();
        var runner = new ShapeExplain(provider, target, sessions[0], sample, directory);
        await sessions[0].Prepare();
        var snapshots = await Task.WhenAll(sessions.Select(session => session.Indexes()));
        var stats = await sessions[0].Usage();
        var candidates = new List<CandidateEvidence>();
        var controls = new List<ShapeComparison>();
        var restored = true;
        try
        {
            foreach (var query in IndexCandidates.Controls(provider)) controls.Add(await runner.Baseline(query, $"control-{query.Label}"));

            // Append A/B runs after all read shapes; the measured load remains the original prefix.
            foreach (var candidate in IndexCandidates.All.Where(candidate => candidate.Id != "D5"))
            {
                candidates.Add(await runner.Evaluate(candidate, snapshots[0]));
            }
            var subject = IndexCandidates.All.Single(candidate => candidate.Id == "D5");
            candidates.Add(provider == StorageProvider.Mongo && runner.IsApplicable(subject, snapshots[0]) is null
                ? await runner.MeasureSubject(subject, catalog, plan, snapshots[0], stats)
                : await runner.Evaluate(subject, snapshots[0]));
        }
        catch (IndexRestoreFailed error)
        {
            restored = false;
            await Console.Error.WriteLineAsync(error.Message);
        }
        finally
        {
            if (!RunBudget.Current.Expired)
            {
                try
                {
                    var after = await Task.WhenAll(sessions.Select(session => session.Indexes()));
                    restored &= snapshots.Zip(after).All(pair => pair.First.Matches(pair.Second));
                }
                catch (Exception error) when (IsEvidenceFailure(error))
                {
                    restored = false;
                    await Console.Error.WriteLineAsync($"Could not verify index restoration: {error.Message}");
                }
            }
        }

        RunBudget.Current.ThrowIfExpired();
        var rows = IndexCandidates.All.Select(candidate => candidates.Find(row => row.Id == candidate.Id) ?? Empty(candidate, "failed", "Not measured: index restoration failed.")).ToArray();
        return new(provider, target.Location, result.Namespaces[0].ContentBytes, rows, controls, stats, restored);
    }

    static CandidateEvidence Empty(IndexCandidate candidate, string status, string note) =>
        new(candidate.Id, candidate.Name, candidate.Kind, status != "not-applicable", status, note, [], []);

    static string UnsupportedProvider(IndexCandidate candidate) => candidate.Id switch
    {
        "D7" => "The redundant standalone sequence number index is specific to SQLite and SQL Server.",
        "D9" => "This source-index candidate is PostgreSQL only.",
        "A1" => "PostgreSQL candidate; SQL Server baseline only.",
        _ => candidate.Providers.Contains(StorageProvider.Mongo) ? "MongoDB-only index." : "SQL-only shape or index."
    };

    static bool IsEvidenceFailure(Exception error) => error is not (IndexRestoreFailed or BudgetExceededException) && !RunBudget.Current.Expired;

    static string Status(List<ShapeComparison> comparisons)
    {
        if (comparisons.Exists(shape => shape.Status == "failed")) return "failed";
        if (comparisons.Exists(shape => shape.Status == "compared")) return "compared";
        return comparisons.Exists(shape => shape.Status == "baseline-only") ? "baseline-only" : "shape-not-issuable";
    }

    static string? CandidateNote(IndexCandidate candidate) => candidate.Id switch
    {
        "A1" => "SQL Server is baseline only; look for a clustered key or secondary index, not an assumed key layout.",
        "A2" => "PostgreSQL pg_trgm GIN is a lower-bound proxy, not the proposed tag table. The captured kernel predicate is replayed unchanged; non-PostgreSQL providers are baseline only.",
        "A4" => "Before = with backfill; after = table without the backfill. This fixture cannot tell whether deployed databases lack these indexes.",
        _ => null
    };

    static long? Size(IndexStats stats, CandidateIndex[] indexes) => stats.IndexSizes is not { } sizes || indexes.Any(index => !sizes.ContainsKey(index.Name))
        ? null
        : indexes.Sum(index => sizes[index.Name]);

    static Dictionary<string, IReadOnlyDictionary<string, long>>? Delta(IndexStats before, IndexStats after)
    {
        if (before.IndexUsage is not { } original || after.IndexUsage is not { } final) return null;
        return original.Where(row => final.ContainsKey(row.Key)).ToDictionary(
            row => row.Key,
            row => (IReadOnlyDictionary<string, long>)row.Value
                .Where(stat => final[row.Key].ContainsKey(stat.Key) && final[row.Key][stat.Key] >= stat.Value)
                .ToDictionary(stat => stat.Key, stat => final[row.Key][stat.Key] - stat.Value, StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    static async Task<EventToAppendToStorage[]> AppendFixture(ShapeCatalog catalog, ShapeLoadPlan plan)
    {
        var types = new ShapeEventTypes(catalog);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var batch = new List<EventToAppendToStorage>();
        foreach (var item in new ShapeEvents(catalog, ShapeEvents.DefaultSeed).ForNamespace(plan.NamespaceIndexes[0]).Take(Math.Min(10, plan.EventsPerNamespace)))
        {
            var schema = await types.GetFor(item.EventTypeId, item.EventTypeGeneration);
            batch.Add(ShapeEventMapping.ToAppend(item, schema.Schema, converter));
        }
        return [.. batch];
    }

    string PathFor(string prefix, string suffix) => Path.Combine(directory, $"{prefix}-{suffix}.plan");

    string? IsApplicable(IndexCandidate candidate, IndexSnapshot snapshot)
    {
        if (!candidate.Providers.Contains(provider)) return UnsupportedProvider(candidate);
        if (candidate.Variant(provider) != IndexVariant.Remove) return null;
        return candidate.Resolve(target.Location, provider).Select(snapshot.RemovalBlocker).FirstOrDefault(reason => reason is not null);
    }

    async Task<CandidateEvidence> Evaluate(IndexCandidate candidate, IndexSnapshot snapshot)
    {
        if (IsApplicable(candidate, snapshot) is { } reason) return Empty(candidate, "not-applicable", reason);
        var variant = candidate.Variant(provider);
        var indexes = candidate.Resolve(target.Location, provider);
        var before = await session.Usage();
        var comparisons = new List<ShapeComparison>();
        var size = variant == IndexVariant.Remove ? Size(before, indexes) : null;
        foreach (var query in candidate.Shapes)
        {
            var prefix = $"{candidate.Id}-{query.Label}";
            var (capture, baseline) = await CaptureBaseline(query, prefix);
            if (capture is null || variant == IndexVariant.Baseline)
            {
                comparisons.Add(baseline);
                continue;
            }
            try
            {
                await using var toggle = session.Toggle(variant, indexes);
                await toggle.Apply();
                if (variant == IndexVariant.Create) size = Size(await session.Usage(), indexes);
                var replay = variant == IndexVariant.Create ? await session.Capture(query, sample) : capture;
                if (replay is null)
                    comparisons.Add(baseline with { Status = "shape-not-issuable", Note = "No read command was captured with the candidate index." });
                else
                    comparisons.Add(baseline with { Status = "compared", After = await session.Explain(replay, PathFor(prefix, "after"), toggle) });
            }
            catch (Exception error) when (IsEvidenceFailure(error))
            {
                comparisons.Add(baseline with { Status = "failed", Note = error.Message });
            }
            await RequireRestored(snapshot);
        }

        var after = await session.Usage();
        return new(
            candidate.Id,
            candidate.Name,
            candidate.Kind,
            true,
            Status(comparisons),
            CandidateNote(candidate),
            [.. indexes.Select(index => index.Name)],
            comparisons,
            size,
            variant == IndexVariant.Remove ? Delta(before, after) : null);
    }

    async Task<ShapeComparison> Baseline(ShapeQuery query, string prefix) => (await CaptureBaseline(query, prefix)).Evidence;

    async Task<(CapturedShape? Capture, ShapeComparison Evidence)> CaptureBaseline(ShapeQuery query, string prefix)
    {
        RunBudget.Current.ThrowIfExpired();
        if (query.Unavailable(provider, sample) is { } reason) return (null, new(query.Label, "shape-not-issuable", Note: reason));
        try
        {
            var capture = await session.Capture(query, sample);
            if (capture is null) return (null, new(query.Label, "shape-not-issuable", Note: "The kernel API emitted no capturable SELECT/find/aggregate/count for this shape."));
            return await ExplainBaseline(query, prefix, capture);
        }
        catch (NotSupportedException error)
        {
            return (null, new(query.Label, "shape-not-issuable", Note: $"The provider could not issue the storage shape: {error.Message}"));
        }
        catch (InvalidOperationException error) when (error.Message.Contains("could not be translated", StringComparison.Ordinal))
        {
            return (null, new(query.Label, "shape-not-issuable", Note: "The pinned EF provider could not translate the kernel query."));
        }
        catch (Exception error) when (IsEvidenceFailure(error))
        {
            return (null, new(query.Label, "failed", Note: error.Message));
        }
    }

    async Task<(CapturedShape? Capture, ShapeComparison Evidence)> ExplainBaseline(ShapeQuery query, string prefix, CapturedShape capture)
    {
        try
        {
            var plan = await session.Explain(capture, PathFor(prefix, "before"));
            return (capture, new(query.Label, "baseline-only", plan));
        }
        catch (Exception error) when (IsEvidenceFailure(error))
        {
            return (null, new(query.Label, "failed", Note: error.Message));
        }
    }

    async Task<CandidateEvidence> MeasureSubject(IndexCandidate candidate, ShapeCatalog catalog, ShapeLoadPlan plan, IndexSnapshot snapshot, IndexStats initial)
    {
        var indexes = candidate.Resolve(target.Location, provider);
        var preAppend = await session.Usage();
        var comparisons = new List<ShapeComparison>();
        try
        {
            var rows = await AppendFixture(catalog, plan);
            var visible = await Append(rows, (ulong)plan.EventsPerNamespace);
            await using var toggle = session.Toggle(IndexVariant.Remove, indexes);
            await toggle.Apply();
            var hidden = await Append(rows, (ulong)(plan.EventsPerNamespace + rows.Length));
            const string note = "One matched batch per arm, visible then hidden. Hidden indexes are still maintained: this is not a drop-cost estimate.";
            comparisons.Add(new("subject-append-ab", "append-only", visible, hidden, note));
        }
        catch (Exception error) when (IsEvidenceFailure(error))
        {
            comparisons.Add(new("subject-append-ab", "failed", Note: error.Message));
        }
        await RequireRestored(snapshot);
        return new(
            candidate.Id,
            candidate.Name,
            candidate.Kind,
            true,
            comparisons[0].Status,
            "No subject reader exists; reader usage delta is measured across all read shapes before append A/B.",
            [indexes[0].Name],
            comparisons,
            Size(initial, indexes),
            Delta(initial, preAppend));
    }

    async Task<PlanEvidence> Append(EventToAppendToStorage[] rows, ulong start)
    {
        var batch = rows.Select((row, index) => row with { SequenceNumber = start + (ulong)index }).ToArray();
        var started = Stopwatch.GetTimestamp();
        if (!(await target.Storage.AppendMany(batch).WaitAsync(RunBudget.Current.Token)).IsSuccess) throw new ExplainFailure("Subject append batch failed.");
        return new([], "append", ReturnedRows: rows.Length, ElapsedMilliseconds: Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    async Task RequireRestored(IndexSnapshot before)
    {
        if (!before.Matches(await session.Indexes())) throw new IndexRestoreFailed($"Index snapshot differs after restoring {target.Location}.");
    }
}
