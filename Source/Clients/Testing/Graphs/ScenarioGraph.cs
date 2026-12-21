// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Testing.Graphs;

/// <summary>
/// Seeds and reads one named graph of a <see cref="GraphScenario"/>, never falling back to another graph that declares the
/// same node label or edge type.
/// </summary>
public sealed class ScenarioGraph
{
    readonly GraphScenario _scenario;
    readonly RunningGraph _graph;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScenarioGraph"/> class.
    /// </summary>
    /// <param name="scenario">The <see cref="GraphScenario"/> the graph runs in.</param>
    /// <param name="graph">The graph to seed and read.</param>
    internal ScenarioGraph(GraphScenario scenario, RunningGraph graph)
    {
        _scenario = scenario;
        _graph = graph;
    }

    /// <summary>
    /// Gets the name of the graph.
    /// </summary>
    public string Name => _graph.Name;

    /// <summary>
    /// Put a node straight into this graph, without an event, for a specification that starts from a given graph.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="key">The key of the node.</param>
    /// <param name="properties">The properties to set, or none for a bare node with only its key.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <exception cref="GraphDoesNotDeclareElement">Thrown when this graph does not declare the label.</exception>
    public Task SeedNode(string label, object key, IReadOnlyDictionary<string, object?>? properties = null) =>
        _scenario.SeedNode(WithNode(label), label, key, properties);

    /// <summary>
    /// Put an edge straight into this graph, without an event. Nodes at either end that do not exist yet are created bare,
    /// as an edge projection would create them.
    /// </summary>
    /// <param name="type">The edge type.</param>
    /// <param name="sourceKey">The key of the node the edge starts at.</param>
    /// <param name="targetKey">The key of the node the edge ends at.</param>
    /// <param name="identity">The value of the identifying property, for an edge type that has one.</param>
    /// <param name="properties">The properties to set.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <exception cref="GraphDoesNotDeclareElement">Thrown when this graph does not declare the edge type.</exception>
    public Task SeedEdge(string type, object sourceKey, object targetKey, object? identity = null, IReadOnlyDictionary<string, object?>? properties = null) =>
        _scenario.SeedEdge(WithEdge(type), type, sourceKey, targetKey, identity, properties);

    /// <summary>
    /// Get a node from this graph.
    /// </summary>
    /// <typeparam name="TNode">The type of the node. Its name is the node label.</typeparam>
    /// <param name="key">The key of the node.</param>
    /// <returns>The node, or null if there is no node with the key.</returns>
    /// <exception cref="GraphDoesNotDeclareElement">Thrown when this graph does not declare the label.</exception>
    public async Task<TNode?> Node<TNode>(object key)
        where TNode : class => await _scenario.Node<TNode>(WithNode(typeof(TNode).Name), key);

    /// <summary>
    /// Get all nodes of a type from this graph.
    /// </summary>
    /// <typeparam name="TNode">The type of the node. Its name is the node label.</typeparam>
    /// <returns>The nodes.</returns>
    /// <exception cref="GraphDoesNotDeclareElement">Thrown when this graph does not declare the label.</exception>
    public async Task<IReadOnlyList<TNode>> Nodes<TNode>()
        where TNode : class => await _scenario.Nodes<TNode>(WithNode(typeof(TNode).Name));

    /// <summary>
    /// Get an edge from this graph.
    /// </summary>
    /// <typeparam name="TEdge">The type of the edge.</typeparam>
    /// <param name="sourceKey">The key of the node the edge starts at.</param>
    /// <param name="targetKey">The key of the node the edge ends at.</param>
    /// <param name="identity">The value of the identifying property, for an edge type that has one.</param>
    /// <returns>The edge, or null if there is no such edge.</returns>
    /// <exception cref="GraphDoesNotDeclareElement">Thrown when this graph does not declare the edge type.</exception>
    public async Task<TEdge?> Edge<TEdge>(object sourceKey, object targetKey, object? identity = null)
        where TEdge : class => await _scenario.Edge<TEdge>(WithEdge(GraphScenario.EdgeTypeOf(typeof(TEdge))), sourceKey, targetKey, identity);

    /// <summary>
    /// Get all edges of a type from this graph.
    /// </summary>
    /// <typeparam name="TEdge">The type of the edge.</typeparam>
    /// <returns>The edges.</returns>
    /// <exception cref="GraphDoesNotDeclareElement">Thrown when this graph does not declare the edge type.</exception>
    public async Task<IReadOnlyList<TEdge>> Edges<TEdge>()
        where TEdge : class => await _scenario.Edges<TEdge>(WithEdge(GraphScenario.EdgeTypeOf(typeof(TEdge))));

    RunningGraph WithNode(string label) =>
        _graph.Definition.Nodes.Any(node => node.Label == label) ? _graph : throw new GraphDoesNotDeclareElement(_graph.Name, label);

    RunningGraph WithEdge(string type) =>
        _graph.Definition.Edges.Any(edge => edge.Type == type) ? _graph : throw new GraphDoesNotDeclareElement(_graph.Name, type);
}
