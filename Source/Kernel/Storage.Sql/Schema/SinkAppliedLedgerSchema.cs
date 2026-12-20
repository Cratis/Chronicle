// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Schema;

#pragma warning disable EF1002 // DDL and catalog SQL come only from constants; the catalog lookup binds the table name.

/// <summary>
/// Provisions and verifies the partition ledger in the read-model database, independently of dynamic read-model tables.
/// </summary>
internal static class SinkAppliedLedgerSchema
{
    const string Table = WellKnownTableNames.SinkAppliedLedger;
    const string PrimaryKey = $"CONSTRAINT PK_{Table} PRIMARY KEY (read_model, partition_hash)";

#pragma warning disable MA0136 // Line endings are SQL whitespace.
    const string SqliteCatalog = """
        SELECT 'C|' || name || '|' || lower(type) || '|' || "notnull" AS "Value" FROM pragma_table_xinfo({0}, 'main') WHERE hidden = 0
        UNION ALL SELECT 'K|' || pk || '|' || name FROM pragma_table_xinfo({0}, 'main') WHERE pk > 0
        """;

    const string PostgreSqlCatalog = """
        SELECT 'C|' || a.attname || '|' || format_type(a.atttypid, a.atttypmod) || '|' || (CASE WHEN a.attnotnull THEN 1 ELSE 0 END) AS "Value"
          FROM pg_attribute a
          WHERE a.attrelid = to_regclass(quote_ident({0}::text)) AND a.attnum > 0 AND NOT a.attisdropped AND a.attgenerated = '' AND a.attidentity = ''
        UNION ALL SELECT 'K|' || k.ord || '|' || a.attname
          FROM pg_index i CROSS JOIN LATERAL unnest(i.indkey::int2[]) WITH ORDINALITY AS k(attnum, ord)
          JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = k.attnum
          WHERE i.indrelid = to_regclass(quote_ident({0}::text)) AND i.indisprimary AND i.indisvalid AND k.ord <= i.indnkeyatts
        """;

    const string SqlServerCatalog = """
        SELECT N'C|' + c.name + N'|' + ty.name + (CASE WHEN ty.name = N'nvarchar' THEN N'(' + (CASE WHEN c.max_length = -1 THEN N'max' ELSE CAST(c.max_length / 2 AS nvarchar(10)) END) + N')' ELSE N'' END) + N'|' + CAST(1 - c.is_nullable AS nvarchar(1)) AS [Value]
          FROM sys.columns c JOIN sys.types ty ON ty.user_type_id = c.user_type_id
          WHERE c.object_id = OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME({0})) AND c.is_identity = 0 AND c.is_computed = 0
        UNION ALL SELECT N'K|' + CAST(ic.key_ordinal AS nvarchar(10)) + N'|' + c.name
          FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
          WHERE i.object_id = OBJECT_ID(QUOTENAME(SCHEMA_NAME()) + N'.' + QUOTENAME({0})) AND i.is_primary_key = 1 AND i.is_disabled = 0 AND ic.key_ordinal > 0
        """;
#pragma warning restore MA0136

    static readonly string[] _key = ["K|1|read_model", "K|2|partition_hash"];

    /// <summary>
    /// Validates the ledger using read-only catalog queries.
    /// </summary>
    /// <param name="context">The context for the read-model database.</param>
    /// <returns>The validation operation.</returns>
    internal static Task Validate(DbContext context) => Ensure(context, provision: false);

    /// <summary>
    /// Creates the ledger if missing, under the same schema lock as other read-model bookkeeping tables.
    /// </summary>
    /// <param name="context">The schema context for the read-model database.</param>
    /// <returns>The provisioning operation.</returns>
    internal static Task Provision(DbContext context) => DatabaseSchemaLock.Run(context, () => Ensure(context, provision: true));

    static async Task Ensure(DbContext context, bool provision)
    {
        var database = context.Database;
        var type = database.GetDatabaseType();
        var (catalog, readModelType, hashType, textType, sequenceType) = type switch
        {
            DatabaseType.PostgreSql => (PostgreSqlCatalog, "character varying(256)", "character varying(64)", "text", "bigint"),
            DatabaseType.SqlServer => (SqlServerCatalog, "nvarchar(256)", "nvarchar(64)", "nvarchar(max)", "bigint"),
            _ => (SqliteCatalog, "text", "text", "text", "integer")
        };
        var lines = await database.SqlQueryRaw<string>(catalog, Table).ToListAsync();
        if (provision && lines.Count == 0)
        {
            var create = type == DatabaseType.SqlServer ? "CREATE TABLE" : "CREATE TABLE IF NOT EXISTS";
            await database.ExecuteSqlRawAsync($"{create} {Table} (read_model {readModelType} NOT NULL, partition_hash {hashType} NOT NULL, partition_key {textType} NOT NULL, sequence_number {sequenceType} NOT NULL, {PrimaryKey})");
            lines = await database.SqlQueryRaw<string>(catalog, Table).ToListAsync();
        }

        string[] expected = [.. _key, $"C|read_model|{readModelType}|1", $"C|partition_hash|{hashType}|1", $"C|partition_key|{textType}|1", $"C|sequence_number|{sequenceType}|1"];
        if (lines.Count != expected.Length || !lines.ToHashSet(StringComparer.Ordinal).SetEquals(expected))
        {
            throw new SchemaNotCurrent(database.GetDbConnection().Database, Table, [lines.Count == 0 ? $"table '{Table}' is missing" : $"table '{Table}' has an unexpected column or primary key definition"]);
        }
    }
}
