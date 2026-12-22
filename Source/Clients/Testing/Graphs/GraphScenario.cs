// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;
extern alias KernelGrpc;

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Graphs;
using Cratis.Chronicle.Projections.Graphs;
using Cratis.Chronicle.Storage.Graphs;
using Cratis.Chronicle.Testing.Events;
using Cratis.Chronicle.Testing.ReadModels;
using Cratis.Json;
using Cratis.Serialization;
using KernelEvents = KernelConcepts::Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Testing.Graphs;

/// <summary>
/// Runs the graph projections of an application against the in-memory graph sink, so a specification can append events
/// and assert the nodes and edges they leave behind.
/// </summary>
/// <remarks>
/// The scenario discovers the node and edge types and the <see cref="IGraphProjection"/> implementations the same way an
/// application does, builds their definitions, and applies the operations the kernel's graph projection engine produces to
/// the same in-memory graph sink the kernel uses. Events get increasing sequence numbers in the order they are appended.
/// The views over the graphs are read the same way, and <see cref="Graph"/> queries them against the in-memory graph.
/// </remarks>
public sealed class GraphScenario : IDisposable
{
    readonly EventStoreForTesting _eventStore;
    readonly JsonSerializerOptions _serializerOptions = new(Globals.JsonSerializerOptions);
    readonly List<RunningGraph> _graphs = [];
    ulong _nextSequenceNumber;

    /// <summary>
    /// Initializes a new instance of the <see cref="GraphScenario"/> class using the default artifacts.
    /// </summary>
    public GraphScenario()
        : this(Defaults.Instance)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GraphScenario"/> class.
    /// </summary>
    /// <param name="defaults">The <see cref="Defaults"/> that provide the artifacts to discover graphs from.</param>
    public GraphScenario(Defaults defaults)
    {
        _eventStore = (EventStoreForTesting)defaults.EventStore;
        var graphs = (_eventStore.Projections as Projections.Projections)?.Graphs;
        foreach (var registration in graphs?.Registrations ?? [])
        {
            _graphs.Add(RunningGraph.Create(registration));
        }

        Views = graphs?.Views ?? GraphViews.Empty;
        QueryExecutor = new InMemoryGraphQueryExecutor(name => _graphs.FirstOrDefault(_ => _.Name == name));
        Graph = new QueryableGraph(Views, QueryExecutor);
    }

    /// <summary>
    /// Gets the <see cref="IGraph"/> for querying views over the in-memory graphs.
    /// </summary>
    public IGraph Graph { get; }

    /// <summary>
    /// Gets the <see cref="IGraphViews"/> the scenario discovered.
    /// </summary>
    public IGraphViews Views { get; }

    /// <summary>
    /// Gets the <see cref="IGraphQueryExecutor"/> that evaluates queries against the in-memory graphs. It is the reference
    /// for the graph query semantics an executor of a host package must match.
    /// </summary>
    public IGraphQueryExecutor QueryExecutor { get; }

    /// <summary>
    /// Append events for an event source. The events are projected onto the graphs immediately.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> the events belong to.</param>
    /// <param name="events">The events to append, in order.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public async Task Append(EventSourceId eventSourceId, params object[] events)
    {
        foreach (var @event in events)
        {
            var (prepared, _) = await ReadModelEvents.Prepare(_eventStore, [(eventSourceId, @event)], persist: false);
            var appended = prepared[0] with
            {
                Context = prepared[0].Context with
                {
                    SequenceNumber = _nextSequenceNumber,
                    Occurred = KernelEvents::EventContext.Empty.Occurred.AddTicks((long)_nextSequenceNumber)
                }
            };

            foreach (var graph in _graphs)
            {
                await graph.Project(appended);
            }

            _nextSequenceNumber++;
        }
    }

    /// <summary>
    /// Put a node straight into the graph, without an event, for a specification that starts from a given graph.
    /// </summary>
    /// <param name="label">The node label.</param>
    /// <param name="key">The key of the node.</param>
    /// <param name="properties">The properties to set, or none for a bare node with only its key.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <exception cref="NoGraphDeclaresElement">Thrown when no graph declares the label.</exception>
    public Task SeedNode(string label, object key, IReadOnlyDictionary<string, object?>? properties = null) =>
        SeedNode(GraphWithNode(label), label, key, properties);

    /// <summary>
    /// Put an edge straight into the graph, without an event, for a specification that starts from a given graph. Nodes at
    /// either end that do not exist yet are created bare, as an edge projection would create them.
    /// </summary>
    /// <param name="type">The edge type.</param>
    /// <param name="sourceKey">The key of the node the edge starts at.</param>
    /// <param name="targetKey">The key of the node the edge ends at.</param>
    /// <param name="identity">The value of the identifying property, for an edge type that has one.</param>
    /// <param name="properties">The properties to set.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <exception cref="NoGraphDeclaresElement">Thrown when no graph declares the edge type.</exception>
    public Task SeedEdge(string type, object sourceKey, object targetKey, object? identity = null, IReadOnlyDictionary<string, object?>? properties = null) =>
        SeedEdge(GraphWithEdge(type), type, sourceKey, targetKey, identity, properties);

    /// <summary>
    /// Get a node.
    /// </summary>
    /// <typeparam name="TNode">The type of the node. Its name is the node label.</typeparam>
    /// <param name="key">The key of the node.</param>
    /// <returns>The node, or null if there is no node with the key.</returns>
    public async Task<TNode?> Node<TNode>(object key)
        where TNode : class => await Node<TNode>(GraphWithNode(typeof(TNode).Name), key);

    /// <summary>
    /// Get all nodes of a type.
    /// </summary>
    /// <typeparam name="TNode">The type of the node. Its name is the node label.</typeparam>
    /// <returns>The nodes.</returns>
    public async Task<IReadOnlyList<TNode>> Nodes<TNode>()
        where TNode : class => await Nodes<TNode>(GraphWithNode(typeof(TNode).Name));

    /// <summary>
    /// Get an edge.
    /// </summary>
    /// <typeparam name="TEdge">The type of the edge.</typeparam>
    /// <param name="sourceKey">The key of the node the edge starts at.</param>
    /// <param name="targetKey">The key of the node the edge ends at.</param>
    /// <param name="identity">The value of the identifying property, for an edge type that has one.</param>
    /// <returns>The edge, or null if there is no such edge.</returns>
    public async Task<TEdge?> Edge<TEdge>(object sourceKey, object targetKey, object? identity = null)
        where TEdge : class => await Edge<TEdge>(GraphWithEdge(EdgeTypeOf(typeof(TEdge))), sourceKey, targetKey, identity);

    /// <summary>
    /// Get all edges of a type.
    /// </summary>
    /// <typeparam name="TEdge">The type of the edge.</typeparam>
    /// <returns>The edges.</returns>
    public async Task<IReadOnlyList<TEdge>> Edges<TEdge>()
        where TEdge : class => await Edges<TEdge>(GraphWithEdge(EdgeTypeOf(typeof(TEdge))));

    /// <summary>
    /// Target one graph by name, for a specification where more than one graph declares the same node label or edge type.
    /// </summary>
    /// <param name="graph">The name of the graph.</param>
    /// <returns>The <see cref="ScenarioGraph"/> that seeds and reads only that graph.</returns>
    /// <exception cref="NoGraphWithName">Thrown when the scenario runs no graph with the name.</exception>
    /// <remarks>
    /// The calls without a graph name pick the first graph that declares the label or edge type. The calls on the returned
    /// <see cref="ScenarioGraph"/> never fall back to another graph: a label or edge type the named graph does not declare is
    /// reported with <see cref="GraphDoesNotDeclareElement"/>.
    /// </remarks>
    public ScenarioGraph InGraph(string graph) =>
        new(this, _graphs.FirstOrDefault(_ => _.Name == graph) ?? throw new NoGraphWithName(graph));

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    /// <summary>
    /// Get the edge type of an edge read model.
    /// </summary>
    /// <param name="type">The edge read model type.</param>
    /// <returns>The edge type from its <see cref="EdgeAttribute"/>, or the type name.</returns>
    internal static string EdgeTypeOf(Type type) => ((EdgeAttribute?)type.GetCustomAttributes(typeof(EdgeAttribute), false).FirstOrDefault())?.Type ?? type.Name;

    /// <summary>
    /// Put a node straight into the given graph.
    /// </summary>
    /// <param name="graph">The graph to seed.</param>
    /// <param name="label">The node label.</param>
    /// <param name="key">The key of the node.</param>
    /// <param name="properties">The properties to set.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    internal Task SeedNode(RunningGraph graph, string label, object key, IReadOnlyDictionary<string, object?>? properties) =>
        Seed(graph, new UpsertNode(new NodeReference(label, key), properties ?? new Dictionary<string, object?>()));

    /// <summary>
    /// Put an edge straight into the given graph.
    /// </summary>
    /// <param name="graph">The graph to seed.</param>
    /// <param name="type">The edge type.</param>
    /// <param name="sourceKey">The key of the node the edge starts at.</param>
    /// <param name="targetKey">The key of the node the edge ends at.</param>
    /// <param name="identity">The value of the identifying property, for an edge type that has one.</param>
    /// <param name="properties">The properties to set.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    internal Task SeedEdge(RunningGraph graph, string type, object sourceKey, object targetKey, object? identity, IReadOnlyDictionary<string, object?>? properties)
    {
        var definition = graph.Definition.GetEdge(type);
        var reference = new EdgeReference(type, new(definition.SourceLabel, sourceKey), new(definition.TargetLabel, targetKey), identity);
        return Seed(graph, new UpsertEdge(reference, properties ?? new Dictionary<string, object?>()));
    }

    /// <summary>
    /// Get a node from the given graph.
    /// </summary>
    /// <typeparam name="TNode">The type of the node. Its name is the node label.</typeparam>
    /// <param name="graph">The graph to read.</param>
    /// <param name="key">The key of the node.</param>
    /// <returns>The node, or null if there is no node with the key.</returns>
    internal async Task<TNode?> Node<TNode>(RunningGraph graph, object key)
        where TNode : class
    {
        var node = await graph.Sink.FindNode(graph.Owner, new NodeReference(typeof(TNode).Name, key));
        return node is null ? null : Deserialize<TNode>(node.Properties, []);
    }

    /// <summary>
    /// Get all nodes of a type from the given graph.
    /// </summary>
    /// <typeparam name="TNode">The type of the node. Its name is the node label.</typeparam>
    /// <param name="graph">The graph to read.</param>
    /// <returns>The nodes.</returns>
    internal async Task<IReadOnlyList<TNode>> Nodes<TNode>(RunningGraph graph)
        where TNode : class
    {
        var nodes = await graph.Sink.GetNodes(typeof(TNode).Name, 0, int.MaxValue);
        return [.. nodes.Elements.Select(node => Deserialize<TNode>(node.Properties, []))];
    }

    /// <summary>
    /// Get an edge from the given graph.
    /// </summary>
    /// <typeparam name="TEdge">The type of the edge.</typeparam>
    /// <param name="graph">The graph to read.</param>
    /// <param name="sourceKey">The key of the node the edge starts at.</param>
    /// <param name="targetKey">The key of the node the edge ends at.</param>
    /// <param name="identity">The value of the identifying property, for an edge type that has one.</param>
    /// <returns>The edge, or null if there is no such edge.</returns>
    internal async Task<TEdge?> Edge<TEdge>(RunningGraph graph, object sourceKey, object targetKey, object? identity)
        where TEdge : class
    {
        var type = EdgeTypeOf(typeof(TEdge));
        var definition = graph.Definition.GetEdge(type);
        var edge = await graph.Sink.FindEdge(graph.Owner, new EdgeReference(type, new(definition.SourceLabel, sourceKey), new(definition.TargetLabel, targetKey), identity));
        return edge is null ? null : Deserialize<TEdge>(edge.Properties, Endpoints(typeof(TEdge), edge.Reference));
    }

    /// <summary>
    /// Get all edges of a type from the given graph.
    /// </summary>
    /// <typeparam name="TEdge">The type of the edge.</typeparam>
    /// <param name="graph">The graph to read.</param>
    /// <returns>The edges.</returns>
    internal async Task<IReadOnlyList<TEdge>> Edges<TEdge>(RunningGraph graph)
        where TEdge : class
    {
        var type = EdgeTypeOf(typeof(TEdge));
        var edges = await graph.Sink.GetEdges(type, 0, int.MaxValue);
        return [.. edges.Elements.Select(edge => Deserialize<TEdge>(edge.Properties, Endpoints(typeof(TEdge), edge.Reference)))];
    }

    IEnumerable<(string Name, object Value)> Endpoints(Type edgeType, EdgeReference edge)
    {
        var namingPolicy = new CamelCaseNamingPolicy();
        foreach (var member in GraphMember.Of(edgeType))
        {
            if (member.Has<IGraphSourceAttribute>()) yield return (namingPolicy.GetPropertyName(member.Name), edge.Source.Key);
            if (member.Has<IGraphTargetAttribute>()) yield return (namingPolicy.GetPropertyName(member.Name), edge.Target.Key);
        }
    }

    TElement Deserialize<TElement>(IReadOnlyDictionary<string, object?> properties, IEnumerable<(string Name, object Value)> extra)
    {
        var json = new JsonObject();
        foreach (var (name, value) in properties) json[name] = JsonSerializer.SerializeToNode(value, _serializerOptions);
        foreach (var (name, value) in extra) json[name] = JsonSerializer.SerializeToNode(value, _serializerOptions);
        return json.Deserialize<TElement>(_serializerOptions)!;
    }

    async Task Seed(RunningGraph graph, GraphOperation operation)
    {
        await graph.Sink.ApplyGraphChanges(new GraphChangeset(graph.Owner, [operation]), new KernelEvents.EventSequenceNumber(_nextSequenceNumber));
        _nextSequenceNumber++;
    }

    RunningGraph GraphWithNode(string label) =>
        _graphs.FirstOrDefault(_ => _.Definition.Nodes.Any(node => node.Label == label)) ?? throw new NoGraphDeclaresElement(label);

    RunningGraph GraphWithEdge(string type) =>
        _graphs.FirstOrDefault(_ => _.Definition.Edges.Any(edge => edge.Type == type)) ?? throw new NoGraphDeclaresElement(type);
}
