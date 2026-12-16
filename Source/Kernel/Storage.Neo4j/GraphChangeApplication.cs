// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Concepts.Graphs;
using Cratis.Chronicle.Storage.Graphs;
using Neo4j.Driver;

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Applies the operations of one <see cref="GraphChangeset"/> in an open transaction.
/// </summary>
/// <remarks>
/// <para>
/// It makes the same decisions as the in-memory graph sink, which is the executable reference: the watermark skips a write,
/// a stale element of the replaying owner reads as absent and is replaced by the first write, an edge creates bare end nodes,
/// and an element is only handed to another owner when it has none.
/// </para>
/// <para>
/// The number of statements follows the node labels and edge types of the changeset, not its operations. It reads every node
/// and edge the operations name with one statement per label or type, decides each operation in order against that state and
/// what the earlier operations wrote, and writes the result with one statement per kind of write and label or type. A delete of
/// a node that an earlier operation of the changeset touched, and a delete that needs an edge count the state cannot follow,
/// first write what is queued; the next run starts from the database. The outcome, including the exception a refused operation
/// throws and which one, is that of applying the operations one at a time.
/// </para>
/// </remarks>
/// <param name="definition">The <see cref="GraphDefinition"/> of the graph.</param>
/// <param name="cypher">The <see cref="GraphCypher"/> generating the statements.</param>
/// <param name="transaction">The open transaction.</param>
/// <param name="owner">The owner of the changeset.</param>
/// <param name="sequence">The event sequence number of the changeset.</param>
/// <param name="generation">The generation the owner writes in: the replay generation while replaying, else the current one.</param>
/// <param name="replayGeneration">The replay generation of the owner, or null when it is not replaying.</param>
public class GraphChangeApplication(
    GraphDefinition definition,
    GraphCypher cypher,
    IAsyncQueryRunner transaction,
    string owner,
    long sequence,
    long generation,
    long? replayGeneration)
{
    readonly GraphChangeState _state = new(owner, sequence, generation);
    readonly GraphChangeBatch _batch = new();

    /// <summary>
    /// Apply the operations of a changeset.
    /// </summary>
    /// <param name="operations">The <see cref="GraphOperation">operations</see>, in order.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NotSupportedException">Thrown when an operation is not one of the five graph operations.</exception>
    /// <exception cref="NodeStillHasEdges">Thrown when an operation deletes a node that edges are attached to, without detaching them.</exception>
    public async Task Apply(IReadOnlyList<GraphOperation> operations)
    {
        if (operations.Any(HoldsNaNKey))
        {
            // The database never matches a NaN key, so the state cannot follow it: the operations are applied one at a time.
            foreach (var operation in operations)
            {
                await new GraphChangeApplication(definition, cypher, transaction, owner, sequence, generation, replayGeneration).ApplyBatched([operation]);
            }

            return;
        }

        await ApplyBatched(operations);
    }

    static bool HoldsNaNKey(GraphOperation operation) => operation switch
    {
        UpsertNode upsert => HoldsNaN(upsert.Node),
        DeleteNode delete => HoldsNaN(delete.Node),
        UpsertEdge upsert => HoldsNaN(upsert.Edge),
        DeleteEdge delete => HoldsNaN(delete.Edge),
        SetProperties { Element: NodeReference node } => HoldsNaN(node),
        SetProperties { Element: EdgeReference edge } => HoldsNaN(edge),
        _ => false
    };

    static bool HoldsNaN(NodeReference node) => GraphKeyComparer.HoldsNaN(node.Key);

    static bool HoldsNaN(EdgeReference edge) => HoldsNaN(edge.Source) || HoldsNaN(edge.Target) || GraphKeyComparer.HoldsNaN(edge.Identity);

    async Task ApplyBatched(IReadOnlyList<GraphOperation> operations)
    {
        var nodes = new HashSet<NodeKey>(NodeKeyComparer.Instance);
        var edges = new HashSet<EdgeKey>(EdgeKeyComparer.Instance);
        var (count, failure) = Collect(operations, nodes, edges);
        await Load(nodes, edges, operations.Take(count).Any(_ => _ is DeleteNode { Detach: false }));
        for (var i = 0; i < count; i++)
        {
            await Decide(operations[i]);
        }

        failure?.Throw();
        await Flush();
    }

    (int Count, ExceptionDispatchInfo? Failure) Collect(IReadOnlyList<GraphOperation> operations, HashSet<NodeKey> nodes, HashSet<EdgeKey> edges)
    {
        for (var i = 0; i < operations.Count; i++)
        {
            try
            {
                Collect(operations[i], nodes, edges);
            }
            catch (Exception ex)
            {
                // An operation is refused at its place in the changeset, after the ones before it have been decided.
                return (i, ExceptionDispatchInfo.Capture(ex));
            }
        }

        return (operations.Count, null);
    }

    void Collect(GraphOperation operation, HashSet<NodeKey> nodes, HashSet<EdgeKey> edges)
    {
        switch (operation)
        {
            case UpsertNode upsert:
                nodes.Add(KeyOf(upsert.Node));
                break;
            case SetProperties { Element: NodeReference node }:
                nodes.Add(KeyOf(node));
                break;
            case DeleteNode delete:
                nodes.Add(KeyOf(delete.Node));
                break;
            case UpsertEdge upsert:
                var key = KeyOf(upsert.Edge);
                edges.Add(key);
                nodes.Add(key.Source);
                nodes.Add(key.Target);
                break;
            case SetProperties { Element: EdgeReference edge }:
                edges.Add(KeyOf(edge));
                break;
            case DeleteEdge delete:
                edges.Add(KeyOf(delete.Edge));
                break;
            default:
                throw new NotSupportedException($"The graph operation '{operation.GetType().Name}' is not supported.");
        }
    }

    async Task Decide(GraphOperation operation)
    {
        switch (operation)
        {
            case UpsertNode upsert:
                await UpsertNode(upsert);
                break;
            case SetProperties { Element: NodeReference node } set:
                await SetNodeProperties(node, set);
                break;
            case SetProperties { Element: EdgeReference edge } set:
                await SetEdgeProperties(edge, set);
                break;
            case DeleteNode delete:
                await DeleteNode(delete);
                break;
            case UpsertEdge upsert:
                await UpsertEdge(upsert);
                break;
            default:
                await DeleteEdge((DeleteEdge)operation);
                break;
        }
    }

    async Task UpsertNode(UpsertNode upsert)
    {
        var key = KeyOf(upsert.Node);
        var stored = _state.Node(key);
        if (stored is { } existing && !existing.IsStale(owner, replayGeneration) && existing.IsAtOrBelowWatermark(sequence))
        {
            return;
        }

        if (stored?.IsStale(owner, replayGeneration) == true)
        {
            // The first write in a replay starts the stale element over.
            await Queue(GraphAction.OnNode(GraphPhase.MakeNodeBare, key, cypher.BareRow(upsert.Node)));
            _state.NodeMadeBare(key);
        }

        await Queue(GraphAction.OnNode(GraphPhase.WriteNode, key, cypher.NodeWriteRow(upsert.Node, upsert.Properties)));
        _state.NodeWritten(key);
    }

    async Task SetNodeProperties(NodeReference node, SetProperties set)
    {
        var key = KeyOf(node);
        if (IsSkipped(_state.Node(key)))
        {
            return;
        }

        await Queue(GraphAction.OnNode(GraphPhase.SetNodeProperties, key, cypher.NodeWriteRow(node, set.Properties)));
        _state.NodeWritten(key);
    }

    async Task SetEdgeProperties(EdgeReference edge, SetProperties set)
    {
        var key = KeyOf(edge);
        if (IsSkipped(_state.Edge(key)))
        {
            return;
        }

        await Queue(GraphAction.OnEdge(GraphPhase.SetEdgeProperties, key, cypher.EdgeWriteRow(edge, set.Properties)));
        _state.EdgeWritten(key);
    }

    async Task DeleteNode(DeleteNode delete)
    {
        var key = KeyOf(delete.Node);
        if (IsSkipped(_state.Node(key)))
        {
            return;
        }

        if (!delete.Detach && _state.CountsUncertain)
        {
            // An earlier operation changed the edges in a way the state cannot count, so the database is asked.
            await Flush();
            await ReadNodes([key]);
        }

        if (_state.Node(key) is not { } stored)
        {
            return;
        }

        if (stored.Edges > 0 && !delete.Detach)
        {
            throw new NodeStillHasEdges(delete.Node);
        }

        await Queue(GraphAction.OnNode(delete.Detach ? GraphPhase.DeleteNodeDetached : GraphPhase.DeleteNode, key, cypher.NodeRow(delete.Node)));
        _state.NodeDeleted(key, delete.Detach);
    }

    async Task UpsertEdge(UpsertEdge upsert)
    {
        var key = KeyOf(upsert.Edge);
        var stored = _state.Edge(key);
        if (stored is { } existing && !existing.IsStale(owner, replayGeneration) && existing.IsAtOrBelowWatermark(sequence))
        {
            return;
        }

        await EnsureEndpoint(upsert.Edge.Source, key.Source);
        await EnsureEndpoint(upsert.Edge.Target, key.Target);
        if (stored?.IsStale(owner, replayGeneration) == true)
        {
            await Queue(GraphAction.OnEdge(GraphPhase.DeleteEdge, key, cypher.EdgeRow(upsert.Edge)));
            _state.EdgeDeleted(key);
        }

        await Queue(GraphAction.OnEdge(GraphPhase.WriteEdge, key, cypher.EdgeWriteRow(upsert.Edge, upsert.Properties)));
        _state.EdgeWritten(key);
    }

    async Task DeleteEdge(DeleteEdge delete)
    {
        var key = KeyOf(delete.Edge);
        if (IsSkipped(_state.Edge(key)))
        {
            return;
        }

        await Queue(GraphAction.OnEdge(GraphPhase.DeleteEdge, key, cypher.EdgeRow(delete.Edge)));
        _state.EdgeDeleted(key);
    }

    async Task EnsureEndpoint(NodeReference node, NodeKey key)
    {
        var stored = _state.Node(key);
        if (stored is null)
        {
            await Queue(GraphAction.OnNode(GraphPhase.EnsureNode, key, cypher.NodeRow(node)));
            _state.NodeEnsured(key);
        }
        else if (stored.IsStale(owner, replayGeneration))
        {
            // The edge needs the node, so it must outlive the sweep. It becomes a bare node that the node mapping can claim again.
            await Queue(GraphAction.OnNode(GraphPhase.MakeNodeBare, key, cypher.BareRow(node)));
            _state.NodeMadeBare(key);
        }
    }

    bool IsSkipped(StoredElement? stored) =>
        stored is not { } element || element.IsStale(owner, replayGeneration) || element.IsAtOrBelowWatermark(sequence);

    NodeKey KeyOf(NodeReference node)
    {
        definition.GetNode(node.Label);
        return new(node.Label, Neo4jValues.ToDriver(node.Key));
    }

    EdgeKey KeyOf(EdgeReference edge)
    {
        Validate(edge);
        var source = Neo4jValues.ToDriver(edge.Source.Key);
        var target = Neo4jValues.ToDriver(edge.Target.Key);
        var identity = edge.Identity is null ? null : Neo4jValues.ToDriver(edge.Identity);
        definition.GetNode(edge.Source.Label);
        definition.GetNode(edge.Target.Label);
        return new(edge.Type, new(edge.Source.Label, source), new(edge.Target.Label, target), identity);
    }

    void Validate(EdgeReference edge)
    {
        var edgeDefinition = definition.GetEdge(edge.Type);
        if ((edgeDefinition.IdentifyingProperty is null) != (edge.Identity is null))
        {
            throw new InvalidOperationException($"The edge type '{edgeDefinition.Type}' {(edgeDefinition.IdentifyingProperty is null ? "does not declare" : "requires")} an identifying property.");
        }

        if (edge.Source.Label != edgeDefinition.SourceLabel || edge.Target.Label != edgeDefinition.TargetLabel)
        {
            throw new InvalidOperationException($"The edge type '{edgeDefinition.Type}' connects '{edgeDefinition.SourceLabel}' to '{edgeDefinition.TargetLabel}'.");
        }
    }

    async Task Load(HashSet<NodeKey> nodes, HashSet<EdgeKey> edges, bool withEdgeCounts)
    {
        foreach (var label in nodes.GroupBy(_ => _.Label, StringComparer.Ordinal))
        {
            await ReadNodes(label.ToList(), withEdgeCounts);
        }

        foreach (var type in edges.GroupBy(_ => _.Type, StringComparer.Ordinal))
        {
            await ReadEdges(type.ToList());
        }
    }

    async Task ReadNodes(List<NodeKey> keys, bool withEdgeCounts = true)
    {
        var records = await Read(cypher.ReadNodeBatch(keys[0].Label, keys.ConvertAll(node => node.Key), withEdgeCounts));
        var found = new Dictionary<long, StoredElement>();
        foreach (var record in records)
        {
            found.TryAdd(record["i"].As<long>(), new StoredElement(record["properties"].As<IReadOnlyDictionary<string, object>>(), withEdgeCounts ? record["edges"].As<long>() : 0));
        }

        for (var i = 0; i < keys.Count; i++)
        {
            _state.LoadNode(keys[i], found.GetValueOrDefault(i));
        }
    }

    async Task ReadEdges(List<EdgeKey> keys)
    {
        var records = await Read(cypher.ReadEdgeBatch(keys[0].Type, keys));
        var found = new Dictionary<long, (StoredElement Stored, long Matches)>();
        foreach (var record in records)
        {
            found.TryAdd(record["i"].As<long>(), (new StoredElement(record["properties"].As<IReadOnlyDictionary<string, object>>()), record["matches"].As<long>()));
        }

        for (var i = 0; i < keys.Count; i++)
        {
            var (stored, matches) = found.TryGetValue(i, out var edge) ? (edge.Stored, edge.Matches) : (null, 0);
            _state.LoadEdge(keys[i], stored, matches);
        }
    }

    async Task Queue(GraphAction action)
    {
        if (!_batch.Allows(action))
        {
            await Flush();
        }

        _batch.Add(action);
    }

    async Task Flush()
    {
        var statements = _batch.Statements(cypher, owner, sequence, generation).ToList();
        _batch.Clear();
        foreach (var statement in statements)
        {
            await Run(statement);
        }
    }

    async Task<IReadOnlyList<IRecord>> Read(CypherStatement statement)
    {
        var cursor = await transaction.RunAsync(statement.Text, statement.ToDriverParameters());
        return await cursor.ToListAsync();
    }

    async Task Run(CypherStatement statement)
    {
        var cursor = await transaction.RunAsync(statement.Text, statement.ToDriverParameters());
        await cursor.ConsumeAsync();
    }
}
