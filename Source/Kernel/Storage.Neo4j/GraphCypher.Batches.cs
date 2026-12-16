// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Graphs;
using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Storage.Neo4j;

/// <content>
/// The statements that read or write many nodes or edges of one label or type at once. Every key, identity and property
/// value travels in the <c language="text">rows</c> parameter. The text only holds identifiers from the
/// <see cref="GraphDefinition"/>, escaped, and parameter references.
/// </content>
public partial class GraphCypher
{
    const string RowProperties = "row.properties";

    /// <summary>
    /// Create the row that identifies a node in a batch.
    /// </summary>
    /// <param name="node">The <see cref="NodeReference"/>.</param>
    /// <returns>The row.</returns>
    internal Dictionary<string, object?> NodeRow(NodeReference node)
    {
        var row = new Dictionary<string, object?> { ["key"] = Neo4jValues.ToDriver(node.Key) };
        definition.GetNode(node.Label);
        return row;
    }

    /// <summary>
    /// Create the row that makes a node bare in a batch.
    /// </summary>
    /// <param name="node">The <see cref="NodeReference"/>.</param>
    /// <returns>The row.</returns>
    internal Dictionary<string, object?> BareRow(NodeReference node)
    {
        var row = NodeRow(node);
        row["base"] = BaseProperties(node);
        return row;
    }

    /// <summary>
    /// Create the row that writes a node in a batch.
    /// </summary>
    /// <param name="node">The <see cref="NodeReference"/>.</param>
    /// <param name="properties">The properties to set. Null removes a property.</param>
    /// <returns>The row.</returns>
    internal Dictionary<string, object?> NodeWriteRow(NodeReference node, IReadOnlyDictionary<string, object?> properties)
    {
        var row = NodeRow(node);
        row["properties"] = Neo4jValues.ToDriver(properties.Where(_ => _.Key != definition.GetNode(node.Label).KeyProperty).ToDictionary(_ => _.Key, _ => _.Value));
        return row;
    }

    /// <summary>
    /// Create the row that identifies an edge in a batch.
    /// </summary>
    /// <param name="edge">The <see cref="EdgeReference"/>.</param>
    /// <returns>The row.</returns>
    internal Dictionary<string, object?> EdgeRow(EdgeReference edge)
    {
        var row = new Dictionary<string, object?>
        {
            ["sourceKey"] = Neo4jValues.ToDriver(edge.Source.Key),
            ["targetKey"] = Neo4jValues.ToDriver(edge.Target.Key)
        };
        if (edge.Identity is not null) row["identity"] = Neo4jValues.ToDriver(edge.Identity);
        definition.GetNode(edge.Source.Label);
        definition.GetNode(edge.Target.Label);
        return row;
    }

    /// <summary>
    /// Create the row that writes an edge in a batch.
    /// </summary>
    /// <param name="edge">The <see cref="EdgeReference"/>.</param>
    /// <param name="properties">The properties to set. Null removes a property.</param>
    /// <returns>The row.</returns>
    internal Dictionary<string, object?> EdgeWriteRow(EdgeReference edge, IReadOnlyDictionary<string, object?> properties)
    {
        var identifying = definition.GetEdge(edge.Type).IdentifyingProperty;
        var row = EdgeRow(edge);
        row["properties"] = Neo4jValues.ToDriver(properties.Where(_ => _.Key != identifying).ToDictionary(_ => _.Key, _ => _.Value));
        return row;
    }

    /// <summary>
    /// Create the statement that reads many nodes of a label, by the index of each in <paramref name="keys"/>.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="keys">The keys, as the driver sends them.</param>
    /// <param name="withEdges">Whether to also count the edges attached to each node. Counting is a degree read per node, so only a delete that must refuse attached edges asks for it.</param>
    /// <returns>The <see cref="CypherStatement"/>. Every record has the index <c language="text">i</c> and the <c language="text">properties</c>, and the number of <c language="text">edges</c> when <paramref name="withEdges"/> is set.</returns>
    internal CypherStatement ReadNodeBatch(string label, IReadOnlyList<object?> keys, bool withEdges = true) =>
        Batch(
            $"UNWIND $rows AS row MATCH {RowPattern("n", label, "row.key")} RETURN row.i AS i, properties(n) AS properties" +
            (withEdges ? ", COUNT { (n)--() } AS edges" : string.Empty),
            keys.Select((key, i) => new Dictionary<string, object?> { ["i"] = (long)i, ["key"] = key }));

    /// <summary>
    /// Create the statement that reads many edges of a type, by the index of each in <paramref name="edges"/>.
    /// </summary>
    /// <param name="type">The edge type.</param>
    /// <param name="edges">The edges.</param>
    /// <returns>The <see cref="CypherStatement"/>. Every record has the index <c language="text">i</c>, the <c language="text">properties</c> of one match and the number of <c language="text">matches</c>.</returns>
    internal CypherStatement ReadEdgeBatch(string type, IReadOnlyList<EdgeKey> edges)
    {
        var definitionOfEdge = definition.GetEdge(type);
        return Batch(
            $"UNWIND $rows AS row MATCH {EdgeBatchMatch(definitionOfEdge)}{IdentityCondition(definitionOfEdge)} " +
            "WITH row, collect(properties(r)) AS found RETURN row.i AS i, found[0] AS properties, size(found) AS matches",
            edges.Select((edge, i) =>
            {
                var row = new Dictionary<string, object?> { ["i"] = (long)i, ["sourceKey"] = edge.Source.Key, ["targetKey"] = edge.Target.Key };
                if (edge.Identity is not null) row["identity"] = edge.Identity;
                return row;
            }));
    }

    /// <summary>
    /// Create the statement that makes many nodes of a label bare.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="rows">The rows from <see cref="BareRow"/>.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement MakeNodesBare(string label, IEnumerable<Dictionary<string, object?>> rows) =>
        Batch($"UNWIND $rows AS row MATCH {RowPattern("n", label, "row.key")} SET n = row.base", rows);

    /// <summary>
    /// Create the statement that makes sure many nodes of a label exist.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="rows">The rows from <see cref="NodeRow"/>.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement EnsureEndpoints(string label, IEnumerable<Dictionary<string, object?>> rows) =>
        Batch($"UNWIND $rows AS row MERGE {RowPattern("n", label, "row.key")}", rows);

    /// <summary>
    /// Create the statement that deletes many nodes of a label.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="rows">The rows from <see cref="NodeRow"/>.</param>
    /// <param name="detach">Whether the edges attached to the nodes are deleted with them.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement DeleteNodes(string label, IEnumerable<Dictionary<string, object?>> rows, bool detach) =>
        Batch($"UNWIND $rows AS row MATCH {RowPattern("n", label, "row.key")} {(detach ? "DETACH DELETE" : "DELETE")} n", rows);

    /// <summary>
    /// Create the statement that creates many nodes of a label when they do not exist, sets properties on them and stamps them.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="rows">The rows from <see cref="NodeWriteRow"/>.</param>
    /// <param name="owner">The owner to stamp.</param>
    /// <param name="sequence">The event sequence number, which becomes the watermark.</param>
    /// <param name="generation">The replay generation of the owner.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement WriteNodes(string label, IEnumerable<Dictionary<string, object?>> rows, string owner, long sequence, long generation) =>
        Stamped(Batch($"UNWIND $rows AS row MERGE {RowPattern("n", label, "row.key")} {RowWriteClause("n")}", rows), owner, sequence, generation);

    /// <summary>
    /// Create the statement that sets properties on many nodes of a label that exist, and stamps them.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="rows">The rows from <see cref="NodeWriteRow"/>.</param>
    /// <param name="owner">The owner to stamp.</param>
    /// <param name="sequence">The event sequence number, which becomes the watermark.</param>
    /// <param name="generation">The replay generation of the owner.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement SetNodesProperties(string label, IEnumerable<Dictionary<string, object?>> rows, string owner, long sequence, long generation) =>
        Stamped(Batch($"UNWIND $rows AS row MATCH {RowPattern("n", label, "row.key")} {RowWriteClause("n")}", rows), owner, sequence, generation);

    /// <summary>
    /// Create the statement that creates many edges of a type when they do not exist, sets properties on them and stamps them.
    /// </summary>
    /// <param name="type">The edge type.</param>
    /// <param name="rows">The rows from <see cref="EdgeWriteRow"/>.</param>
    /// <param name="owner">The owner to stamp.</param>
    /// <param name="sequence">The event sequence number, which becomes the watermark.</param>
    /// <param name="generation">The replay generation of the owner.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement WriteEdges(string type, IEnumerable<Dictionary<string, object?>> rows, string owner, long sequence, long generation)
    {
        var definitionOfEdge = definition.GetEdge(type);
        var source = definition.GetNode(definitionOfEdge.SourceLabel);
        var target = definition.GetNode(definitionOfEdge.TargetLabel);
        var relationship = definitionOfEdge.IdentifyingProperty is { } identifying
            ? $"[r:{Escape(type)} {{{Escape(identifying)}: row.identity}}]"
            : $"[r:{Escape(type)}]";
        var stamp = IsSingleDatabase ? $", r.{Escape(GraphBookkeeping.Namespace)} = $namespace" : string.Empty;
        return Stamped(
            Batch(
                $"UNWIND $rows AS row MATCH {RowPattern("s", source.Label, "row.sourceKey")} MATCH {RowPattern("t", target.Label, "row.targetKey")} " +
                $"MERGE (s)-{relationship}->(t) {RowWriteClause("r", stamp)}",
                rows),
            owner,
            sequence,
            generation);
    }

    /// <summary>
    /// Create the statement that sets properties on one edge of each row that exists, and stamps it.
    /// </summary>
    /// <param name="type">The edge type.</param>
    /// <param name="rows">The rows from <see cref="EdgeWriteRow"/>.</param>
    /// <param name="owner">The owner to stamp.</param>
    /// <param name="sequence">The event sequence number, which becomes the watermark.</param>
    /// <param name="generation">The replay generation of the owner.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement SetEdgesProperties(string type, IEnumerable<Dictionary<string, object?>> rows, string owner, long sequence, long generation)
    {
        var definitionOfEdge = definition.GetEdge(type);
        return Stamped(
            Batch(
                $"UNWIND $rows AS row MATCH {EdgeBatchMatch(definitionOfEdge)}{IdentityCondition(definitionOfEdge)} " +
                $"WITH row, head(collect(r)) AS r {RowWriteClause("r")}",
                rows),
            owner,
            sequence,
            generation);
    }

    /// <summary>
    /// Create the statement that deletes many edges of a type. The end nodes stay.
    /// </summary>
    /// <param name="type">The edge type.</param>
    /// <param name="rows">The rows from <see cref="EdgeRow"/>.</param>
    /// <returns>The <see cref="CypherStatement"/>.</returns>
    internal CypherStatement DeleteEdges(string type, IEnumerable<Dictionary<string, object?>> rows)
    {
        var definitionOfEdge = definition.GetEdge(type);
        return Batch($"UNWIND $rows AS row MATCH {EdgeBatchMatch(definitionOfEdge)}{IdentityCondition(definitionOfEdge)} DELETE r", rows);
    }

    static string IdentityCondition(GraphEdgeDefinition edge) =>
        edge.IdentifyingProperty is { } identifying ? $" WHERE r.{Escape(identifying)} = row.identity" : string.Empty;

    static string RowWriteClause(string alias, string stamp = "") =>
        WriteClause(alias, stamp).Replace("$properties", RowProperties, StringComparison.Ordinal);

    string EdgeBatchMatch(GraphEdgeDefinition edge)
    {
        var source = definition.GetNode(edge.SourceLabel);
        var target = definition.GetNode(edge.TargetLabel);
        return $"{RowPattern("s", source.Label, "row.sourceKey")}-[r:{Escape(edge.Type)}]->{RowPattern("t", target.Label, "row.targetKey")}";
    }

    string RowPattern(string alias, string label, string keyExpression)
    {
        var node = definition.GetNode(label);
        var stamp = IsSingleDatabase ? $", {Escape(GraphBookkeeping.Namespace)}: $namespace" : string.Empty;
        return $"({alias}:{Escape(node.Label)} {{{Escape(node.KeyProperty)}: {keyExpression}{stamp}}})";
    }

    CypherStatement Batch(string text, IEnumerable<Dictionary<string, object?>> rows)
    {
        var parameters = new Dictionary<string, object?> { ["rows"] = rows.ToList() };
        if (IsSingleDatabase) parameters["namespace"] = @namespace;
        return new(text, parameters);
    }

    CypherStatement Stamped(CypherStatement statement, string owner, long sequence, long generation) =>
        statement with
        {
            Parameters = new Dictionary<string, object?>(statement.Parameters)
            {
                ["owner"] = owner,
                ["sequence"] = sequence,
                ["generation"] = generation
            }
        };
}
