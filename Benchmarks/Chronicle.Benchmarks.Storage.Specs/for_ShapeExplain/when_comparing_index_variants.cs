// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeExplain;

public class when_comparing_index_variants
{
    [Fact]
    void should_cover_the_audit_candidates()
    {
        Assert.Equal(Enumerable.Range(1, 9).Select(i => $"D{i}"), IndexCandidates.All.Where(row => row.Kind == CandidateKind.Drop).Select(row => row.Id));
        Assert.Equal(Enumerable.Range(1, 4).Select(i => $"A{i}"), IndexCandidates.All.Where(row => row.Kind == CandidateKind.Add).Select(row => row.Id));
        Assert.All(IndexCandidates.All.SelectMany(row => row.Providers.Select(provider => (row, provider))), item =>
        {
            Assert.NotEmpty(item.row.Resolve(item.provider == StorageProvider.Mongo ? "ns/events" : "events", item.provider));
            Assert.NotEmpty(item.row.Shapes);
        });
    }

    [Fact]
    void should_report_a_full_scan_regression_for_the_affected_shape_only()
    {
        var before = new PlanEvidence(["ix_type"], "IXSCAN", ExaminedKeys: 5, ExaminedRows: 5);
        var after = new PlanEvidence([], "COLLSCAN", ExaminedKeys: 0, ExaminedRows: 50);
        ShapeComparison[] shapes = [new("filtered-page", "compared", before, after), new("tail", "compared", before, before)];
        var evidence = new CandidateEvidence("D1", "ix_type", CandidateKind.Drop, true, "compared", null, ["ix_type"], shapes);

        var cell = ExplainReport.Cell(evidence);

        Assert.Contains("filtered-page: plan regresses to COLLSCAN (examined ×10)", cell);
        Assert.Contains("IXSCAN [ix_type] → COLLSCAN [no named index], keys examined 5 → 0, rows/docs examined 5 → 50", cell);
        Assert.Contains("tail: no plan change", cell);
    }

    [Fact]
    void should_disable_and_rebuild_only_the_named_sql_server_index()
    {
        var database = new SqlExplainDatabase(StorageProvider.SqlServer, string.Empty);
        var sql = SqlIndexToggle.Commands(database, IndexVariant.Remove, new("events", "ix_type", []));
        Assert.Equal(("ALTER INDEX [ix_type] ON [events] DISABLE", "ALTER INDEX [ix_type] ON [events] REBUILD"), sql);
    }

    [Theory]
    [InlineData("ix_type", false)]
    [InlineData("missing", true)]
    async Task should_restore_sqlite_after_apply(string index, bool failure)
    {
        var path = Path.Combine(Path.GetTempPath(), $"bench4b-{Guid.NewGuid():N}.db");
        var database = new SqlExplainDatabase(StorageProvider.Sqlite, $"Data Source={path};Pooling=False");
        var token = TestContext.Current.CancellationToken;
        try
        {
            await database.Execute("CREATE TABLE events (Type TEXT); CREATE INDEX ix_type ON events (Type)", token);
            var before = await Snapshot(database, token);
            await using (var toggle = new SqlIndexToggle(database, IndexVariant.Remove, [new("events", index, [])]))
            {
                if (failure)
                {
                    await Assert.ThrowsAsync<SqliteException>(toggle.Apply);
                }
                else
                {
                    await toggle.Apply();
                    await using var command = SqlExplainDatabase.Command(toggle.Transaction!.Connection!, toggle.Transaction, "SELECT count(*) FROM sqlite_schema WHERE name='ix_type'");
                    Assert.Equal(0L, await command.ExecuteScalarAsync(token));
                }
            }
            Assert.Equal(before, await Snapshot(database, token));
        }
        finally
        {
            File.Delete(path);
        }
    }

    static Task<List<string>> Snapshot(SqlExplainDatabase database, CancellationToken token) =>
        database.Read("SELECT sql FROM sqlite_schema WHERE type='index' AND tbl_name=@table", "events", row => row.GetString(0), token);
}
