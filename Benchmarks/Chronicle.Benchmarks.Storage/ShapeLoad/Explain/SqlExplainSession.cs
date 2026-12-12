// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Diagnostics;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Explains captured SQL on the host-owned fixture.</summary>
/// <param name="database">The fixture connection factory.</param>
/// <param name="target">The loaded storage target.</param>
/// <param name="capture">The primary kernel statement recorder.</param>
/// <param name="tags">The named-tag hydration recorder.</param>
internal sealed class SqlExplainSession(SqlExplainDatabase database, ShapeTarget target, QueryCapture capture, NamedTagCapture tags) : IShapeExplainSession
{
    /// <inheritdoc/>
    public Task Prepare() => database.Provider switch
    {
        StorageProvider.PostgreSql or StorageProvider.Sqlite => Analyze(),
        _ => Task.CompletedTask
    };

    /// <inheritdoc/>
    public async Task<CapturedShape?> Capture(ShapeQuery query, ShapeSample sample)
    {
        var recorder = query.NamedTags ? tags.Capture : capture;
        var label = Guid.NewGuid().ToString("N");
        using (recorder.Begin(label)) await query.Issue(target.Storage, sample).WaitAsync(RunBudget.Current.Token);
        return recorder.Queries.TryGetValue(label, out var captured) ? new SqlShape(captured) : null;
    }

    /// <inheritdoc/>
    public Task<IndexSnapshot> Indexes() => new SqlIndexStats(database, target.Location).Snapshot();

    /// <inheritdoc/>
    public Task<IndexStats> Usage() => new SqlIndexStats(database, target.Location).Measure();

    /// <inheritdoc/>
    public IIndexToggle Toggle(IndexVariant variant, CandidateIndex[] indexes) => new SqlIndexToggle(database, variant, indexes);

    /// <inheritdoc/>
    public Task<PlanEvidence> Explain(CapturedShape query, string rawPlanPath, IIndexToggle? toggle = null)
    {
        var captured = ((SqlShape)query).Query;
        var transaction = (toggle as SqlIndexToggle)?.Transaction;
        return database.Provider switch
        {
            StorageProvider.Sqlite => ExplainSqlite(captured, rawPlanPath, transaction),
            StorageProvider.PostgreSql => ExplainPostgres(captured, rawPlanPath, transaction),
            _ => ExplainSqlServer(captured, rawPlanPath)
        };
    }

    static void RequirePlan(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.StartsWith("not captured", StringComparison.Ordinal)) throw new ExplainFailure(text);
    }

    async Task Analyze()
    {
        var token = RunBudget.Current.Token;
        await database.Execute($"ANALYZE {database.Identifier(target.Location)}", token);
        await database.Execute($"ANALYZE {database.Identifier(EventSequenceMigrator.NamedTagsTable)}", token);
    }

    async Task<PlanEvidence> ExplainSqlite(CapturedQuery query, string path, DbTransaction? transaction)
    {
        var started = Stopwatch.GetTimestamp();
        var text = string.Empty;
        for (var i = 0; i < 5; i++)
        {
            text = transaction is null
                ? await database.Plans.Explain(query)
                : await Replay(query, "EXPLAIN QUERY PLAN ", 3, transaction);
            RequirePlan(text);
        }
        var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds / 5;
        await File.WriteAllTextAsync(path, text, RunBudget.Current.Token);
        return PlanParsers.Sqlite(text) with { ElapsedMilliseconds = elapsed, RawPlanPath = Path.GetFileName(path) };
    }

    async Task<PlanEvidence> ExplainPostgres(CapturedQuery query, string path, DbTransaction? transaction)
    {
        var text = await Replay(query, "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) ", 0, transaction);
        await File.WriteAllTextAsync(path, text, RunBudget.Current.Token);
        return PlanParsers.PostgreSql(text) with { RawPlanPath = Path.GetFileName(path) };
    }

    async Task<PlanEvidence> ExplainSqlServer(CapturedQuery query, string path)
    {
        var summary = await database.Plans.Explain(query, path);
        RequirePlan(summary);
        var xml = await File.ReadAllTextAsync(path, RunBudget.Current.Token);
        return PlanParsers.SqlServer(xml, summary) with { RawPlanPath = Path.GetFileName(path) };
    }

    async Task<string> Replay(CapturedQuery query, string prefix, int column, DbTransaction? transaction)
    {
        var token = RunBudget.Current.Token;
        await using var owned = transaction is null ? await database.Open(token) : null;
        var connection = owned ?? transaction!.Connection!;
        await using var command = SqlExplainDatabase.Command(connection, transaction, prefix + query.Sql);
        foreach (var parameter in query.Parameters) SqlPlanQueries.AddParameter(command, parameter);
        await using var reader = await command.ExecuteReaderAsync(token);
        var rows = new List<string>();
        while (await reader.ReadAsync(token)) rows.Add(reader.GetString(column));
        return string.Join('\n', rows);
    }
}
