// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Builds advisory descendant predicates using delimited identifiers and parameter placeholders.
/// </summary>
internal static class JsonCandidateSql
{
    const string EmptyJsonObject = "{{}}";

    /// <summary>
    /// Creates a candidate query while leaving exact identity comparison to the path walker.
    /// </summary>
    /// <param name="type">The SQL provider.</param>
    /// <param name="table">The delimited table name.</param>
    /// <param name="column">The delimited JSON column name.</param>
    /// <param name="key">The delimited root key column name.</param>
    /// <param name="stringsOnly">Whether a composite identity supplied an exact string leaf.</param>
    /// <returns>The query, or null for unsupported providers.</returns>
    internal static string? Create(DatabaseType type, string table, string column, string key, bool stringsOnly) => type switch
    {
        DatabaseType.Sqlite => Sqlite(table, column, stringsOnly),
        DatabaseType.PostgreSql => PostgreSql(table, column, stringsOnly),
        DatabaseType.SqlServer => SqlServer(table, column, key, stringsOnly),
        _ => null
    };

    /// <summary>
    /// Creates an advisory scalar candidate query that walks the identity path.
    /// </summary>
    /// <param name="type">The SQL provider.</param>
    /// <param name="table">The delimited table name.</param>
    /// <param name="column">The delimited JSON column name.</param>
    /// <param name="key">The delimited root key column name.</param>
    /// <param name="segments">The number of parameterized identity path segments.</param>
    /// <param name="integralIndex">The integral key parameter index, if narrowing integral values is safe.</param>
    /// <returns>The query, or null for unsupported providers.</returns>
    internal static string? CreateScalarPath(DatabaseType type, string table, string column, string key, int segments, int? integralIndex) => type switch
    {
        DatabaseType.Sqlite => SqliteScalarPath(table, column, key, segments, integralIndex),
        DatabaseType.PostgreSql => PostgreSqlScalarPath(table, column, key, segments, integralIndex),
        DatabaseType.SqlServer => SqlServerScalarPath(table, column, key, segments, integralIndex),
        _ => null
    };

    static string SegmentAtDepth(int segments, bool castAsText = false)
    {
        var cases = Enumerable.Range(0, segments).Select(depth => $"WHEN {depth} THEN {(castAsText ? $"CAST({{{depth + 2}}} AS text)" : $"{{{depth + 2}}}")}");
        return $"CASE w.depth {string.Join(' ', cases)} END";
    }

#pragma warning disable MA0136 // Line endings in these SQL statements are whitespace between clauses.
    static string SqliteScalarPath(string table, string column, string key, int segments, int? integralIndex)
    {
        var numeric = integralIndex is { } index ? $"(type='integer' AND atom={{{index}}}) OR type='real'" : "type IN ('integer','real','true','false')";
        return $$"""
            SELECT t.* FROM {{table}} t WHERE t.{{key}} IN (
                WITH RECURSIVE walk(row_id,node,type,atom,depth) AS (
                    SELECT s.{{key}}, s.{{column}}, json_type(s.{{column}}),
                        CASE WHEN json_type(s.{{column}}) IN ('array','object') THEN NULL ELSE json_extract(s.{{column}},'$') END, 0
                    FROM {{table}} s WHERE json_valid(s.{{column}})
                    UNION ALL
                    SELECT w.row_id, e.value, e.type, e.atom, CASE WHEN w.type='array' THEN w.depth ELSE w.depth+1 END
                    FROM walk w, json_each(CASE WHEN w.depth < {{segments}} AND w.type IN ('array','object') THEN w.node END) e
                    WHERE w.type='array' OR e.key = {{SegmentAtDepth(segments)}})
                SELECT row_id FROM walk
                WHERE (depth = {{segments}} OR (depth = {{segments - 1}} AND type NOT IN ('array','object')))
                    AND ({{numeric}} OR (type='text' AND (atom={0} OR atom={1}))))
            """;
    }

    static string PostgreSqlScalarPath(string table, string column, string key, int segments, int? integralIndex)
    {
        var numeric = integralIndex is { } index
            ? $"(jsonb_typeof(node)='number' AND (node = to_jsonb(CAST({{{index}}} AS bigint)) OR node::text !~ '^-?[0-9]+$'))"
            : "jsonb_typeof(node) IN ('number','boolean')";
        return $$"""
            SELECT t.* FROM {{table}} t WHERE t.{{key}} IN (
                WITH RECURSIVE walk(row_id,node,depth) AS (
                    SELECT s.{{key}}, s.{{column}}, 0 FROM {{table}} s WHERE s.{{column}} IS NOT NULL
                    UNION ALL
                    SELECT w.row_id, c.value, CASE WHEN jsonb_typeof(w.node)='array' THEN w.depth ELSE w.depth+1 END
                    FROM walk w CROSS JOIN LATERAL jsonb_array_elements(CASE
                        WHEN w.depth >= {{segments}} THEN NULL
                        WHEN jsonb_typeof(w.node)='array' THEN w.node
                        WHEN jsonb_typeof(w.node)='object' THEN jsonb_build_array(w.node -> ({{SegmentAtDepth(segments, castAsText: true)}})) END) c(value))
                SELECT row_id FROM walk
                WHERE (depth = {{segments}} OR (depth = {{segments - 1}} AND jsonb_typeof(node) NOT IN ('array','object')))
                    AND ({{numeric}} OR node = to_jsonb(CAST({0} AS text)) OR node = to_jsonb(CAST({1} AS text))))
            """;
    }

    static string SqlServerScalarPath(string table, string column, string key, int segments, int? integralIndex)
    {
        var numeric = integralIndex is { } index
            ? $"(w.kind=2 AND (TRY_CONVERT(bigint,w.node)={{{index}}} OR TRY_CONVERT(bigint,w.node) IS NULL))"
            : "w.kind IN (2,3)";
        return $$"""
            WITH walk AS (
                SELECT {{key}} AS row_id, N'[' + CAST({{column}} AS nvarchar(max)) + N']' AS node, CAST(4 AS int) AS kind, CAST(0 AS int) AS depth
                FROM {{table}} WHERE ISJSON({{column}})=1
                UNION ALL
                SELECT w.row_id, j.value, CAST(j.type AS int), CASE WHEN w.kind=4 THEN w.depth ELSE w.depth+1 END
                FROM walk w CROSS APPLY OPENJSON(CASE WHEN w.depth < {{segments}} AND w.kind IN (4,5) THEN w.node ELSE N'{{EmptyJsonObject}}' END) j
                WHERE w.kind=4 OR j.[key] = ({{SegmentAtDepth(segments)}}) COLLATE Latin1_General_100_BIN2)
            SELECT t.* FROM {{table}} t WHERE EXISTS (SELECT 1 FROM walk w WHERE w.row_id=t.{{key}}
                AND (w.depth = {{segments}} OR (w.depth = {{segments - 1}} AND w.kind IN (0,1,2,3)))
                AND ({{numeric}} OR (w.kind=1 AND (w.node = {0} COLLATE Latin1_General_100_BIN2 OR w.node = {1} COLLATE Latin1_General_100_BIN2))))
            OPTION (MAXRECURSION 0)
            """;
    }

#pragma warning restore MA0136

    static string Sqlite(string table, string column, bool stringsOnly)
    {
        // Composite identities may themselves be stored as JSON text inside a string node.
        // Admit any string containing an opening brace/bracket rather than parsing it in SQL.
        // This is deliberately broad: only the in-memory structural comparison decides a match.
        var other = stringsOnly
            ? "(j.type='text' AND (instr(j.atom,char(123))>0 OR instr(j.atom,char(91))>0))"
            : "j.type IN ('integer','real','true','false')";
        return $"SELECT t.* FROM {table} t WHERE EXISTS (SELECT 1 FROM json_tree(CASE WHEN json_valid(t.{column}) THEN t.{column} ELSE NULL END) j WHERE {other} OR j.atom = {{0}} OR j.atom = {{1}})";
    }

    static string PostgreSql(string table, string column, bool stringsOnly)
    {
        var leaves = stringsOnly
            ? "@ == $v || @ == $w"
            : "@.type() == \"number\" || @.type() == \"boolean\" || @ == $v || @ == $w";
        var encoded = stringsOnly
            ? $" OR EXISTS (SELECT 1 FROM jsonb_path_query(t.{column}, '$.**') j(value) WHERE jsonb_typeof(j.value)='string' AND (strpos(j.value::text,chr(123))>0 OR strpos(j.value::text,chr(91))>0))"
            : string.Empty;
        return $"SELECT t.* FROM {table} t WHERE jsonb_path_exists(t.{column}, '$.** ? ({leaves})', jsonb_build_object('v', CAST({{0}} AS text), 'w', CAST({{1}} AS text))){encoded}";
    }

    static string SqlServer(string table, string column, string key, bool stringsOnly)
    {
        var other = stringsOnly
            ? "(n.kind=1 AND (CHARINDEX(NCHAR(123),n.node)>0 OR CHARINDEX(NCHAR(91),n.node)>0))"
            : "n.kind IN (2,3)";
        return $"WITH json_nodes AS (SELECT {key} AS row_id, CAST({column} AS nvarchar(max)) AS node, CAST(5 AS int) AS kind FROM {table} WHERE ISJSON({column})=1 UNION ALL SELECT n.row_id, j.value, CAST(j.type AS int) FROM json_nodes n CROSS APPLY OPENJSON(CASE WHEN n.kind IN (4,5) THEN n.node ELSE N'{{{{}}}}' END) j) SELECT t.* FROM {table} t WHERE EXISTS (SELECT 1 FROM json_nodes n WHERE n.row_id=t.{key} AND ({other} OR (n.kind=1 AND (n.node={{0}} OR n.node={{1}})))) OPTION (MAXRECURSION 0)";
    }
}
