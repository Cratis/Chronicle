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
    /// <param name="path">The identity path, consisting only of simple segments.</param>
    /// <param name="integralIndex">The integral key parameter index, if narrowing integral values is safe.</param>
    /// <returns>The query, or null for unsupported providers or paths.</returns>
    internal static string? CreateScalarPath(DatabaseType type, string table, string column, string key, IReadOnlyList<string> path, int? integralIndex)
    {
        if (path.Count == 0 || !path.All(IsSimplePathSegment)) return null;
        return type switch
        {
            DatabaseType.Sqlite => SqliteScalarPath(table, column, path.Count, integralIndex),
            DatabaseType.PostgreSql => PostgreSqlScalarPath(table, column, path, integralIndex),
            DatabaseType.SqlServer => SqlServerScalarPath(table, column, key, path.Count, integralIndex),
            _ => null
        };
    }

    static bool IsSimplePathSegment(string segment) => segment.Length > 0 && segment.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');

    static string SegmentAtDepth(int segments, bool castAsText = false)
    {
        var cases = Enumerable.Range(0, segments).Select(depth => $"WHEN {depth} THEN {(castAsText ? $"CAST({{{depth + 2}}} AS text)" : $"{{{depth + 2}}}")}");
        return $"CASE w.depth {string.Join(' ', cases)} END";
    }

#pragma warning disable MA0136 // Line endings in these SQL statements are whitespace between clauses.
    static string SqliteScalarPath(string table, string column, int segments, int? integralIndex)
    {
        var numeric = integralIndex is { } index ? $"(j.type='integer' AND j.atom={{{index}}}) OR j.type='real'" : "j.type IN ('integer','real','true','false')";
        var leaf = $"{{{segments + 1}}}";

        // For a single segment, the parent path can only contain array indexes (object keys start with a dot).
        var path = segments == 1
            ? $"(j.key={leaf} OR typeof(j.key)='integer' OR j.key IS NULL) AND instr(j.path,'.')=0"
            : SqliteParentPath(segments, leaf);
        return $$"""
            SELECT t.* FROM {{table}} t WHERE EXISTS (
                SELECT 1 FROM json_tree(CASE WHEN json_valid(t.{{column}}) THEN t.{{column}} END) j
                WHERE ({{numeric}} OR (j.type='text' AND (j.atom={0} OR j.atom={1})))
                    AND {{path}})
            """;
    }

    static string SqliteParentPath(int segments, string leaf)
    {
        var parentSegments = string.Join(',', Enumerable.Range(0, segments - 1).Select(depth => $"({depth},{{{depth + 2}}})"));
        var previous = $"{{{segments}}}";

        // Compare only the parent path of eligible scalar nodes. Indexes don't consume a segment.
        // Decode quoted keys to recognize JSON escapes; a key with an embedded quote cannot match a simple segment.
        const string quotedKey = "substr(w.rest,2,instr(substr(w.rest,3),'\"')+1)";
        return $$"""
            (j.key={{leaf}} OR j.key={{previous}} OR typeof(j.key)='integer') AND EXISTS (
                WITH RECURSIVE expected(depth,name) AS (VALUES {{parentSegments}}),
                walk(rest,depth) AS (
                    SELECT substr(j.path,2), 0
                    UNION ALL
                    SELECT substr(rest,instr(rest,']')+1), depth FROM walk WHERE substr(rest,1,1)='['
                    UNION ALL
                    SELECT substr(w.rest,length(e.name)+2), w.depth+1 FROM walk w JOIN expected e ON w.depth=e.depth
                    WHERE substr(w.rest,1,length(e.name)+1)='.'||e.name
                        AND substr(w.rest,length(e.name)+2,1) IN ('','.','[')
                    UNION ALL
                    SELECT substr(w.rest,length({{quotedKey}})+2), w.depth+1 FROM walk w JOIN expected e ON w.depth=e.depth
                    WHERE substr(w.rest,1,2)='."'
                        AND CASE WHEN json_valid({{quotedKey}}) THEN json_extract({{quotedKey}},'$') END=e.name)
                SELECT 1 FROM walk WHERE rest='' AND (
                    (depth={{segments - 1}} AND (j.key={{leaf}} OR typeof(j.key)='integer'))
                    OR (depth={{segments - 2}} AND j.key={{previous}})))
            """;
    }

    static string PostgreSqlScalarPath(string table, string column, IReadOnlyList<string> path, int? integralIndex)
    {
        var segments = path.Count;
        var numeric = integralIndex is { } index
            ? $"(jsonb_typeof(node)='number' AND (node = to_jsonb(CAST({{{index}}} AS bigint)) OR node::text !~ '^-?[0-9]+$'))"
            : "jsonb_typeof(node) IN ('number','boolean')";
        var prefilter = PostgreSqlScalarPrefilter(path, integralIndex is not null);
        return $$"""
            SELECT t.* FROM {{table}} t WHERE CASE WHEN jsonb_path_exists(t.{{column}}, '{{prefilter}}',
                jsonb_build_object('v', CAST({0} AS text), 'w', CAST({1} AS text))) THEN EXISTS (
                WITH RECURSIVE walk(node,depth) AS (
                    SELECT t.{{column}}, 0
                    UNION ALL
                    SELECT c.value, CASE WHEN jsonb_typeof(w.node)='array' THEN w.depth ELSE w.depth+1 END
                    FROM walk w CROSS JOIN LATERAL jsonb_array_elements(CASE
                        WHEN w.depth >= {{segments}} THEN NULL
                        WHEN jsonb_typeof(w.node)='array' THEN w.node
                        WHEN jsonb_typeof(w.node)='object' THEN jsonb_build_array(w.node -> ({{SegmentAtDepth(segments, castAsText: true)}})) END) c(value))
                SELECT 1 FROM walk
                WHERE (depth = {{segments}} OR (depth = {{segments - 1}} AND jsonb_typeof(node) NOT IN ('array','object')))
                    AND ({{numeric}} OR node = to_jsonb(CAST({0} AS text)) OR node = to_jsonb(CAST({1} AS text))))
                ELSE FALSE END
            """;
    }

    static string PostgreSqlScalarPrefilter(IReadOnlyList<string> path, bool integral)
    {
        var prefixes = new List<string> { "$" };
        foreach (var segment in path)
        {
            prefixes.Add($"{prefixes[^1]}.\"{segment}\"");
        }

        // JSONPath cannot distinguish 7 from 7.0. It can also unwrap a leaf array, which the recheck rejects.
        var leaves = integral
            ? "@.type() == \"number\" || @ == $v || @ == $w"
            : "@.type() == \"number\" || @.type() == \"boolean\" || @ == $v || @ == $w";

        // Lax member access unwraps only one array layer. Admit rows with a nested array on any parent prefix.
        var nested = prefixes.SkipLast(1).Select(prefix => $"exists({prefix}[*].type() ? (@ == \"array\"))");
        return $"lax $.type() ? (exists({prefixes[^1]} ? ({leaves})) || exists({prefixes[^2]} ? ({leaves})) || {string.Join(" || ", nested)})";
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
