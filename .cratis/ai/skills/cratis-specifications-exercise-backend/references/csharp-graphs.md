<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-graphs.md -->
# Prove C# graph projections and graph reads

Names are illustrative; the application's own domain language replaces them.

## Graph scenario

`GraphScenario` (package `Cratis.Chronicle.Testing`, namespace `Cratis.Chronicle.Testing.Graphs`) runs the application's discovered graph projections, node and edge types against an in-memory graph, so a spec appends events and asserts the nodes and edges they leave. Events get increasing sequence numbers in append order.

```csharp
using var scenario = new GraphScenario();
await scenario.Append(depotId, new DepotOpened("North"));
await scenario.Append(parcelId, new ParcelRouted(depotId));

(await scenario.Node<DepotNode>(depotId)).Name.ShouldEqual("North");
(await scenario.Edge<RoutedThrough>(parcelId, depotId)).ShouldNotBeNull();
```

| Member | Use |
| --- | --- |
| `new GraphScenario()` / `new GraphScenario(defaults)` | Discovered artifacts / explicit `Defaults` |
| `await Append(eventSourceId, events)` | Run the events through the graph projections |
| `await SeedNode(label, key[, properties])` | Seed a node the events then build on |
| `await SeedEdge(type, sourceKey, targetKey[, identity][, properties])` | Seed an edge; `identity` separates parallel edges of one type |
| `await Node<TNode>(key)` / `Nodes<TNode>()` | One node or `null` / every node of that type |
| `await Edge<TEdge>(sourceKey, targetKey[, identity])` / `Edges<TEdge>()` | One edge or `null` / every edge of that type |
| `Graph` | An `IGraph` that evaluates view queries against the in-memory graph |
| `Views` / `QueryExecutor` | The graph views and the executor behind `Graph` |

Assert absence too: after a removal, `Node<T>(key)` returns `null`.

`NoGraphDeclaresElement` (a node label or edge type no discovered graph declares) and `NoGraphWithName` (a view queries a graph the scenario does not run) both mean discovery did not find the node and edge types or the graph projection: make them discoverable, or list them in explicit `Defaults`.

## Substitute the graph in an application spec

For code that reads through `IGraph` (package `Cratis.Arc.Neo4j.Chronicle.Testing`), replace it in the spec's service collection:

- `services.UseGraph(scenario.Graph)` evaluates the real query clauses against a `GraphScenario`'s graph. Choose this when what the query selects matters.
- `services.UseGraphSubstitute()` returns a `GraphSubstitute`: `.Returns<TView>(views)` sets what a view answers, and `Executions` lists the `GraphQuery` values asked, in order. Clauses are built as in production, so an invalid selector fails the same way, but they are not evaluated: `ToList` answers every view set up and `FirstOrDefault` the first. Assert the recorded query to prove what it selects. A view nothing was set up for answers with no views.

For code that runs Cypher through `IGraphSession` (package `Cratis.Arc.Neo4j.Testing`):

- `services.UseGraphSessionSubstitute()` returns a `GraphSessionSubstitute`: `.Returns<T>(cypherFragment, rows)` answers any query whose Cypher contains the fragment, ignoring case; a query nothing was set up for returns no rows. `Executions` lists each `GraphExecution` (`Cypher`, `Parameters`), with parameters converted as the real session does, so a concept appears as its primitive. `Run` and the driver `Session` are not available on the substitute: the code under test must use `Query` or `QuerySingle`.
- `services.UseGraphSession(session)` installs any other `IGraphSession`.

A substitute proves the query the code builds and how it handles rows; it does not prove Neo4j's evaluation. Prove that against a running graph database.
