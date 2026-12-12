// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MongoDB.Bson;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Extracts comparable metrics without including losing plans.</summary>
internal static partial class PlanParsers
{
    static readonly string[] _sqliteStages = ["SEARCH", "SCAN", "USE TEMP B-TREE"];

    [GeneratedRegex(@"USING (?:COVERING )?INDEX (?<name>[^\s(]+)|USING (?<pk>INTEGER PRIMARY KEY)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SqliteIndexes { get; }

    [GeneratedRegex(@"logical reads (?<count>\d+)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex LogicalReads { get; }

    /// <summary>Reads SQLite planner output.</summary>
    /// <param name="text">The plan detail lines.</param>
    /// <returns>The winning indexes and operators.</returns>
    internal static PlanEvidence Sqlite(string text) => new(
        Names(SqliteIndexes.Matches(text).Select(match => match.Groups["name"].Success ? match.Groups["name"].Value : match.Groups["pk"].Value)),
        string.Join(" + ", _sqliteStages.Where(stage => text.Contains(stage, StringComparison.Ordinal))));

    /// <summary>Reads PostgreSQL JSON execution statistics.</summary>
    /// <param name="text">The JSON plan.</param>
    /// <returns>The winning plan metrics.</returns>
    internal static PlanEvidence PostgreSql(string text)
    {
        using var document = JsonDocument.Parse(text);
        var report = document.RootElement[0];
        var root = report.GetProperty("Plan");
        var nodes = PostgresNodes(root).ToArray();
        return new(
            Names(nodes.Select(node => Text(node, "Index Name"))),
            Stages(nodes.Select(node => Text(node, "Node Type"))),
            ExaminedRows: nodes.Where(node => Text(node, "Relation Name") is not null)
                .Sum(node => (Number(node, "Actual Rows") + Number(node, "Rows Removed by Filter") + Number(node, "Rows Removed by Index Recheck")) * Number(node, "Actual Loops")),
            ReturnedRows: Number(root, "Actual Rows"),
            Buffers: Number(root, "Shared Hit Blocks") + Number(root, "Shared Read Blocks"),
            ElapsedMilliseconds: report.GetProperty("Execution Time").GetDouble());
    }

    /// <summary>Reads MongoDB execution statistics and the winning plan.</summary>
    /// <param name="plan">The explain response.</param>
    /// <returns>The winning plan metrics.</returns>
    internal static PlanEvidence Mongo(BsonDocument plan)
    {
        var documents = MongoDocuments(plan).ToArray();
        var winning = documents.SelectMany(doc => doc.Elements).First(element => element.Name == "winningPlan").Value;
        var stats = documents.SelectMany(doc => doc.Elements).First(element => element.Name == "executionStats").Value.AsBsonDocument;
        var nodes = MongoDocuments(winning).ToArray();
        return new(
            Names(nodes.Select(node => node.GetValue("indexName", BsonNull.Value)).OfType<BsonString>().Select(name => name.Value)),
            Stages(nodes.Select(node => node.GetValue("stage", BsonNull.Value)).OfType<BsonString>().Select(stage => stage.Value)),
            stats["totalKeysExamined"].ToInt64(),
            stats["totalDocsExamined"].ToInt64(),
            stats["nReturned"].ToInt64(),
            ElapsedMilliseconds: stats["executionTimeMillis"].ToDouble());
    }

    /// <summary>Reads SQL Server's actual plan and IO statistics.</summary>
    /// <param name="xml">The ShowPlan XML.</param>
    /// <param name="statistics">The STATISTICS IO messages.</param>
    /// <returns>The winning plan metrics.</returns>
    internal static PlanEvidence SqlServer(string xml, string statistics)
    {
        var document = XDocument.Parse(xml);
        var nodes = document.Descendants().Where(node => node.Name.LocalName == "RelOp").ToArray();
        var counters = document.Descendants().Where(node => node.Name.LocalName == "RunTimeCountersPerThread").ToArray();
        var timings = document.Descendants().Where(node => node.Name.LocalName == "QueryTimeStats");
        var reads = LogicalReads.Matches(statistics).Select(match => long.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture)).ToArray();
        var rootCounters = nodes.Where(node => !node.Ancestors().Any(parent => parent.Name.LocalName == "RelOp"))
            .SelectMany(node => node.Elements().Where(child => child.Name.LocalName == "RunTimeInformation").Elements());
        return new(
            Names(document.Descendants().Where(node => node.Name.LocalName == "Object" && node.Parent?.Name.LocalName == "IndexScan")
                .Select(node => node.Attribute("Index")?.Value.Trim('[', ']'))),
            Stages(nodes.Select(node => node.Attribute("PhysicalOp")?.Value)),
            ExaminedRows: Sum(counters, "ActualRowsRead"),
            ReturnedRows: Sum(rootCounters, "ActualRows"),
            Buffers: reads.Length == 0 ? null : reads.Sum(),
            ElapsedMilliseconds: Sum(timings, "ElapsedTime"));
    }

    static string? Text(JsonElement node, string name) => node.TryGetProperty(name, out var value) ? value.GetString() : null;

    static long Number(JsonElement node, string name) => node.TryGetProperty(name, out var value) ? (long)value.GetDouble() : 0;

    static long? Sum(IEnumerable<XElement> nodes, string name)
    {
        var values = nodes.Select(node => (long?)node.Attribute(name)).OfType<long>().ToArray();
        return values.Length == 0 ? null : values.Sum();
    }

    static string[] Names(IEnumerable<string?> values) => [.. values.OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    static string Stages(IEnumerable<string?> values) => string.Join(" + ", values.OfType<string>().Distinct(StringComparer.Ordinal));

    static IEnumerable<JsonElement> PostgresNodes(JsonElement node)
    {
        yield return node;
        if (node.TryGetProperty("Plans", out var children))
        {
            foreach (var nested in children.EnumerateArray().SelectMany(PostgresNodes)) yield return nested;
        }
    }

    static IEnumerable<BsonDocument> MongoDocuments(BsonValue node)
    {
        if (node is BsonDocument document)
        {
            yield return document;
            foreach (var nested in document.Values.SelectMany(MongoDocuments)) yield return nested;
        }
        else if (node is BsonArray array)
        {
            foreach (var nested in array.SelectMany(MongoDocuments)) yield return nested;
        }
    }
}
