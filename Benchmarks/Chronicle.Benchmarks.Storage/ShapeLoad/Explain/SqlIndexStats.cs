// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Globalization;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Reads index definitions, size, and usage from SQL catalogues.</summary>
/// <param name="database">The benchmark database.</param>
/// <param name="sequence">The loaded sequence table.</param>
internal sealed class SqlIndexStats(SqlExplainDatabase database, string sequence)
{
    const string SqliteSnapshot = "SELECT name, COALESCE(sql, '') FROM sqlite_schema WHERE type='index' AND tbl_name=@table ORDER BY name";
    const string PostgresSnapshot =
        "SELECT c.relname, pg_get_indexdef(i.indexrelid), NOT (i.indisvalid AND i.indisready), i.indisprimary " +
        "FROM pg_index i JOIN pg_class c ON c.oid=i.indexrelid " +
        "WHERE i.indrelid=to_regclass(quote_ident(@table)) ORDER BY c.relname ";
    const string SqlServerSnapshot =
        "SELECT i.name, CONCAT(i.type_desc, ':', i.is_unique, ':', i.filter_definition, ':', " +
        "STRING_AGG(CONCAT(QUOTENAME(c.name), ':', ic.is_descending_key, ':', ic.is_included_column), ',') " +
        "WITHIN GROUP (ORDER BY ic.key_ordinal, ic.index_column_id)), i.is_disabled, " +
        "CONVERT(bit, CASE WHEN i.index_id=1 OR i.is_primary_key=1 OR i.is_unique_constraint=1 THEN 1 ELSE 0 END) " +
        "FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id " +
        "JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id " +
        "WHERE i.object_id=OBJECT_ID(QUOTENAME(@table)) AND i.name IS NOT NULL " +
        "GROUP BY i.name, i.type_desc, i.is_unique, i.filter_definition, i.is_disabled, i.index_id, i.is_primary_key, i.is_unique_constraint " +
        "ORDER BY i.name ";
    const string PostgresUsage =
        "SELECT indexrelname, pg_relation_size(indexrelid), idx_scan, idx_tup_read, idx_tup_fetch " +
        "FROM pg_stat_user_indexes WHERE relid=to_regclass(quote_ident(@table)) ";
    const string SqlServerUsage =
        "SELECT i.name, sizes.bytes, COALESCE(u.user_seeks, 0), COALESCE(u.user_scans, 0), COALESCE(u.user_lookups, 0), COALESCE(u.user_updates, 0) " +
        "FROM sys.indexes i " +
        "JOIN (SELECT object_id, index_id, SUM(used_page_count)*8192 AS bytes FROM sys.dm_db_partition_stats GROUP BY object_id,index_id) sizes " +
        "ON sizes.object_id=i.object_id AND sizes.index_id=i.index_id " +
        "LEFT JOIN sys.dm_db_index_usage_stats u ON u.database_id=DB_ID() AND u.object_id=i.object_id AND u.index_id=i.index_id " +
        "WHERE i.object_id=OBJECT_ID(QUOTENAME(@table)) AND i.index_id>1 ";

    /// <summary>Snapshots the indexes on the sequence and named-tag tables.</summary>
    /// <returns>The current index definitions.</returns>
    internal async Task<IndexSnapshot> Snapshot()
    {
        var sql = database.Provider switch
        {
            StorageProvider.Sqlite => SqliteSnapshot,
            StorageProvider.PostgreSql => PostgresSnapshot,
            _ => SqlServerSnapshot
        };
        var indexes = new List<IndexDefinition>();
        foreach (var table in Tables())
        {
            IndexDefinition Project(DbDataReader reader) => new(table, reader.GetString(0), reader.GetString(1), reader.FieldCount > 2 && reader.GetBoolean(2), reader.FieldCount > 3 && reader.GetBoolean(3));
            indexes.AddRange(await database.Read(sql, table, Project, RunBudget.Current.Token));
        }
        return new(indexes);
    }

    /// <summary>Reads the available physical sizes and usage counters.</summary>
    /// <returns>Measurements for the sequence and named-tag tables.</returns>
    internal Task<IndexStats> Measure() => database.Provider == StorageProvider.Sqlite ? SqliteSizes() : ServerSizes();

    static long Long(DbDataReader row, int column) => Convert.ToInt64(row.GetValue(column), CultureInfo.InvariantCulture);

    async Task<IndexStats> SqliteSizes()
    {
        var relations = Tables();
        var indexes = (await Snapshot()).Definitions.Select(index => index.Name).ToHashSet(StringComparer.Ordinal);
        try
        {
            var rows = await database.Read(
                "SELECT name, SUM(pgsize) FROM dbstat GROUP BY name",
                string.Empty,
                row => (Name: row.GetString(0), Bytes: row.GetInt64(1)),
                RunBudget.Current.Token);
            var sizes = rows.ToDictionary(row => row.Name, row => row.Bytes, StringComparer.Ordinal);
            return new(
                sizes.Where(row => indexes.Contains(row.Key)).ToDictionary(StringComparer.Ordinal),
                null,
                [.. relations.Select(name => new RelationSize(name, null, sizes.TryGetValue(name, out var bytes) ? bytes : null, null))],
                "SQLite dbstat page bytes; logical data bytes and index usage are not exposed.");
        }
        catch (SqliteException error) when (error.Message.Contains("no such table: dbstat", StringComparison.Ordinal))
        {
            return new(null, null, [.. relations.Select(name => new RelationSize(name, null, null, null))], "dbstat unavailable; logical data bytes and index usage are not exposed.");
        }
    }

    async Task<IndexStats> ServerSizes()
    {
        var postgres = database.Provider == StorageProvider.PostgreSql;
        var indexSql = postgres ? PostgresUsage : SqlServerUsage;
        var sizeSql = postgres
            ? "SELECT pg_table_size(to_regclass(quote_ident(@table))), pg_total_relation_size(to_regclass(quote_ident(@table)))"
            : "SELECT SUM(CASE WHEN index_id<=1 THEN used_page_count ELSE 0 END)*8192, SUM(used_page_count)*8192 FROM sys.dm_db_partition_stats WHERE object_id=OBJECT_ID(QUOTENAME(@table))";
        var sizes = new Dictionary<string, long>(StringComparer.Ordinal);
        var usage = new Dictionary<string, IReadOnlyDictionary<string, long>>(StringComparer.Ordinal);
        var relations = new List<RelationSize>();
        string[] counters = postgres ? ["idx_scan", "idx_tup_read", "idx_tup_fetch"] : ["seeks", "scans", "lookups", "updates"];
        foreach (var table in Tables())
        {
            relations.AddRange(await database.Read(sizeSql, table, row => new RelationSize(table, null, Long(row, 0), Long(row, 1)), RunBudget.Current.Token));
            (string Name, long Bytes, Dictionary<string, long> Counters) Project(DbDataReader row)
            {
                var values = counters.Select((counter, index) => (counter, Value: Long(row, index + 2)))
                    .ToDictionary(stat => stat.counter, stat => stat.Value, StringComparer.Ordinal);
                return (row.GetString(0), Long(row, 1), values);
            }
            var indexes = await database.Read(indexSql, table, Project, RunBudget.Current.Token);
            foreach (var index in indexes)
            {
                sizes.Add(index.Name, index.Bytes);
                usage.Add(index.Name, index.Counters);
            }
        }
        var note = postgres
            ? "pg_table_size includes TOAST; pg_total_relation_size also includes indexes. Counter deltas can lag snapshots and omit transactional plans."
            : "Sizes are allocated used pages; physical table bytes include the clustered key when present.";
        return new(sizes, usage, relations, note);
    }

    string[] Tables() => [sequence, EventSequenceMigrator.NamedTagsTable];
}
