// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j;

/// <summary>
/// Holds what the database contains for the elements of one changeset, and follows the effect of every action the changeset
/// queues, so a later operation decides on what an earlier one wrote without asking the database again.
/// </summary>
/// <remarks>
/// Only the bookkeeping and the edge counts are followed, because they are all the decisions read. When an effect on an
/// edge count cannot be known exactly, <see cref="CountsUncertain"/> is set and the caller reads the node again.
/// </remarks>
/// <param name="owner">The owner of the changeset.</param>
/// <param name="sequence">The event sequence number of the changeset.</param>
/// <param name="generation">The generation the owner writes in.</param>
internal sealed class GraphChangeState(string owner, long sequence, long generation)
{
    static readonly string[] _bookkeeping = [GraphBookkeeping.Watermark, GraphBookkeeping.Owner, GraphBookkeeping.Generation];

    readonly Dictionary<NodeKey, StoredElement?> _nodes = new(NodeKeyComparer.Instance);
    readonly Dictionary<EdgeKey, EdgeState?> _edges = new(EdgeKeyComparer.Instance);

    /// <summary>
    /// Gets whether the edge count of a node may differ from what is held here, so it has to be read again before it decides.
    /// </summary>
    public bool CountsUncertain { get; private set; }

    /// <summary>
    /// Set what the database holds for a node.
    /// </summary>
    /// <param name="key">The <see cref="NodeKey"/>.</param>
    /// <param name="stored">The stored node, or null when it does not exist.</param>
    public void LoadNode(NodeKey key, StoredElement? stored) => _nodes[key] = stored;

    /// <summary>
    /// Set what the database holds for an edge.
    /// </summary>
    /// <param name="key">The <see cref="EdgeKey"/>.</param>
    /// <param name="stored">The stored edge, or null when it does not exist.</param>
    /// <param name="matches">The number of edges that match the key.</param>
    public void LoadEdge(EdgeKey key, StoredElement? stored, long matches) => _edges[key] = stored is null ? null : new(stored, matches);

    /// <summary>
    /// Get a node.
    /// </summary>
    /// <param name="key">The <see cref="NodeKey"/>.</param>
    /// <returns>The stored node, or null when it does not exist.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the node was never loaded.</exception>
    public StoredElement? Node(NodeKey key) =>
        _nodes.TryGetValue(key, out var stored) ? stored : throw new InvalidOperationException($"The node '{key.Label}' was not read before it was used.");

    /// <summary>
    /// Get an edge.
    /// </summary>
    /// <param name="key">The <see cref="EdgeKey"/>.</param>
    /// <returns>The stored edge, or null when it does not exist.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the edge was never loaded.</exception>
    public StoredElement? Edge(EdgeKey key) =>
        _edges.TryGetValue(key, out var stored) ? stored?.Stored : throw new InvalidOperationException($"The edge '{key.Type}' was not read before it was used.");

    /// <summary>
    /// A node was written: it exists and is stamped.
    /// </summary>
    /// <param name="key">The <see cref="NodeKey"/>.</param>
    public void NodeWritten(NodeKey key) => _nodes[key] = Stamp(_nodes.GetValueOrDefault(key) ?? new StoredElement(new Dictionary<string, object>()));

    /// <summary>
    /// A node was made bare: its bookkeeping is gone.
    /// </summary>
    /// <param name="key">The <see cref="NodeKey"/>.</param>
    public void NodeMadeBare(NodeKey key)
    {
        if (_nodes.GetValueOrDefault(key) is { } stored)
        {
            _nodes[key] = stored with { Properties = stored.Properties.Where(_ => !_bookkeeping.Contains(_.Key)).ToDictionary(_ => _.Key, _ => _.Value) };
        }
    }

    /// <summary>
    /// A node was ensured: it exists.
    /// </summary>
    /// <param name="key">The <see cref="NodeKey"/>.</param>
    public void NodeEnsured(NodeKey key) => _nodes[key] = _nodes.GetValueOrDefault(key) ?? new StoredElement(new Dictionary<string, object>());

    /// <summary>
    /// A node was deleted, with the edges attached to it when it is detached.
    /// </summary>
    /// <param name="key">The <see cref="NodeKey"/>.</param>
    /// <param name="detach">Whether the edges were deleted with it.</param>
    public void NodeDeleted(NodeKey key, bool detach)
    {
        var edgeCount = _nodes.GetValueOrDefault(key)?.Edges ?? 0;
        _nodes[key] = null;
        if (!detach) return;

        foreach (var edge in _edges.Where(_ => _.Value is not null && AttachedTo(_.Key, key)).Select(_ => _.Key).ToList())
        {
            _edges[edge] = null;
        }

        if (edgeCount > 0) CountsUncertain = true;
    }

    /// <summary>
    /// An edge was written: it exists and is stamped, and is counted on its end nodes when it is new.
    /// </summary>
    /// <param name="key">The <see cref="EdgeKey"/>.</param>
    public void EdgeWritten(EdgeKey key)
    {
        if (_edges.GetValueOrDefault(key) is { } existing)
        {
            _edges[key] = existing with { Stored = Stamp(existing.Stored) };
            return;
        }

        _edges[key] = new(Stamp(new StoredElement(new Dictionary<string, object>())), 1);
        CountOnEnds(key, 1);
    }

    /// <summary>
    /// An edge was deleted, with every edge that matched it.
    /// </summary>
    /// <param name="key">The <see cref="EdgeKey"/>.</param>
    public void EdgeDeleted(EdgeKey key)
    {
        if (_edges.GetValueOrDefault(key) is not { } existing) return;

        _edges[key] = null;
        CountOnEnds(key, -existing.Matches);
    }

    static bool AttachedTo(EdgeKey edge, NodeKey node) =>
        NodeKeyComparer.Instance.Equals(edge.Source, node) || NodeKeyComparer.Instance.Equals(edge.Target, node);

    StoredElement Stamp(StoredElement stored)
    {
        var properties = stored.Properties.ToDictionary(_ => _.Key, _ => _.Value);
        properties[GraphBookkeeping.Watermark] = sequence;
        if (stored.Owner is null || stored.Owner == owner)
        {
            properties[GraphBookkeeping.Owner] = owner;
            properties[GraphBookkeeping.Generation] = generation;
        }

        return stored with { Properties = properties };
    }

    void CountOnEnds(EdgeKey key, long change)
    {
        if (NodeKeyComparer.Instance.Equals(key.Source, key.Target))
        {
            CountsUncertain = true;
            return;
        }

        CountOn(key.Source, change);
        CountOn(key.Target, change);
    }

    void CountOn(NodeKey key, long change)
    {
        if (_nodes.GetValueOrDefault(key) is { } stored)
        {
            _nodes[key] = stored with { Edges = stored.Edges + change };
        }
    }

    sealed record EdgeState(StoredElement Stored, long Matches);
}
