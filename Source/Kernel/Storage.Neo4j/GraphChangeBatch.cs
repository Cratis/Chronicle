// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Holds the writes of one run of a changeset and writes them as one statement per kind and per label or type.
/// </summary>
/// <remarks>
/// A run executes its writes in the order of <see cref="GraphPhase"/>, not in the order they were queued. That is the same
/// result as the queued order as long as no element is written twice in the run and no delete follows a write that touched the
/// element: <see cref="Allows"/> refuses such a write, and the caller flushes the run first.
/// </remarks>
internal sealed class GraphChangeBatch
{
    readonly List<GraphAction> _actions = [];
    readonly Dictionary<NodeKey, int> _nodePhase = new(NodeKeyComparer.Instance);
    readonly Dictionary<NodeKey, int> _edgeTouch = new(NodeKeyComparer.Instance);
    readonly Dictionary<EdgeKey, int> _edgePhase = new(EdgeKeyComparer.Instance);
    readonly HashSet<NodeKey> _deleted = new(NodeKeyComparer.Instance);

    /// <summary>
    /// Gets whether the run holds nothing.
    /// </summary>
    public bool IsEmpty => _actions.Count == 0;

    /// <summary>
    /// Gets whether an action can join the run without changing the result.
    /// </summary>
    /// <param name="action">The <see cref="GraphAction"/>.</param>
    /// <returns>True when it can, false when the run has to be written first.</returns>
    public bool Allows(GraphAction action)
    {
        var phase = (int)action.Phase;
        if (action.Node is { } node)
        {
            var isDelete = action.Phase is GraphPhase.DeleteNode or GraphPhase.DeleteNodeDetached;
            return _nodePhase.GetValueOrDefault(node) < phase && (!isDelete || _edgeTouch.GetValueOrDefault(node) < phase);
        }

        var edge = action.Edge!.Value;
        return _edgePhase.GetValueOrDefault(edge) < phase &&
            (action.Phase != GraphPhase.DeleteEdge || (!_deleted.Contains(edge.Source) && !_deleted.Contains(edge.Target)));
    }

    /// <summary>
    /// Add an action that <see cref="Allows"/> accepted.
    /// </summary>
    /// <param name="action">The <see cref="GraphAction"/>.</param>
    public void Add(GraphAction action)
    {
        var phase = (int)action.Phase;
        _actions.Add(action);
        if (action.Node is { } node)
        {
            _nodePhase[node] = phase;
            if (action.Phase is GraphPhase.DeleteNode or GraphPhase.DeleteNodeDetached) _deleted.Add(node);
            return;
        }

        var edge = action.Edge!.Value;
        _edgePhase[edge] = phase;
        _edgeTouch[edge.Source] = Math.Max(_edgeTouch.GetValueOrDefault(edge.Source), phase);
        _edgeTouch[edge.Target] = Math.Max(_edgeTouch.GetValueOrDefault(edge.Target), phase);
    }

    /// <summary>
    /// Create the statements of the run, in the order they have to run.
    /// </summary>
    /// <param name="cypher">The <see cref="GraphCypher"/> generating the statements.</param>
    /// <param name="owner">The owner of the changeset.</param>
    /// <param name="sequence">The event sequence number of the changeset.</param>
    /// <param name="generation">The generation the owner writes in.</param>
    /// <returns>The <see cref="CypherStatement">statements</see>.</returns>
    public IEnumerable<CypherStatement> Statements(GraphCypher cypher, string owner, long sequence, long generation) =>
        _actions
            .GroupBy(_ => (_.Phase, _.Name))
            .OrderBy(_ => _.Key.Phase)
            .Select(group =>
            {
                var rows = group.Select(_ => _.Row).ToList();
                return group.Key.Phase switch
                {
                    GraphPhase.DeleteEdge => cypher.DeleteEdges(group.Key.Name, rows),
                    GraphPhase.DeleteNode => cypher.DeleteNodes(group.Key.Name, rows, false),
                    GraphPhase.DeleteNodeDetached => cypher.DeleteNodes(group.Key.Name, rows, true),
                    GraphPhase.MakeNodeBare => cypher.MakeNodesBare(group.Key.Name, rows),
                    GraphPhase.EnsureNode => cypher.EnsureEndpoints(group.Key.Name, rows),
                    GraphPhase.WriteNode => cypher.WriteNodes(group.Key.Name, rows, owner, sequence, generation),
                    GraphPhase.SetNodeProperties => cypher.SetNodesProperties(group.Key.Name, rows, owner, sequence, generation),
                    GraphPhase.WriteEdge => cypher.WriteEdges(group.Key.Name, rows, owner, sequence, generation),
                    _ => cypher.SetEdgesProperties(group.Key.Name, rows, owner, sequence, generation)
                };
            });

    /// <summary>
    /// Empty the run.
    /// </summary>
    public void Clear()
    {
        _actions.Clear();
        _nodePhase.Clear();
        _edgeTouch.Clear();
        _edgePhase.Clear();
        _deleted.Clear();
    }
}
