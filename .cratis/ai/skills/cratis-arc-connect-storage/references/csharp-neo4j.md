<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/references/csharp-neo4j.md -->
# Read a projected graph in C#

Reference `Cratis.Arc.Neo4j` in an Arc host with the ASP.NET shared framework; register `arc.WithNeo4j()` (without the Arc builder: `services.AddCratisNeo4j()` or `hostBuilder.AddCratisNeo4j()`, same `configureOptions` and `configureNeo4j` callbacks). Set `Cratis:Neo4j:Server` (Bolt URI) and `EventStore` to the writer's event store. Supply `UserName` and `PasswordSecret` (name of a configuration key; wins over literal `Password`). Match `DatabasePrefix` if set. Use `ConnectionResolution` for dynamic placement or identity.

Default `DatabaseMode: PerNamespace` selects a database using `GraphDatabaseName.For(prefix, eventStore, namespace)` with the writer's namespace. If the writer customizes placement use `configureNeo4j: n => n.WithNamespaceResolver<DispatchNamespace>().WithDatabaseNameResolver<DispatchDatabase>()`, implementing `IGraphNamespaceResolver` and `IGraphDatabaseNameResolver`; each has one `string Resolve()` for the current tenant, and the namespace must equal the one the writer projects into. For `DatabaseMode: Single`, match `SingleDatabase` (default `neo4j`); **every** node and relationship read must be namespace-scoped. A bound parameter is not an access predicate.

Inject scoped `IGraphSession graph`. Single-database example:

```csharp
const string cypher = "MATCH (d:Depot) WHERE d._namespace = $namespace AND d.code = $code RETURN d.name AS name";
var names = await graph.Query<string>(cypher, new { code });
var first = await graph.QuerySingle<string>(cypher, new { code });
var cursor = await graph.Run(cypher, new { code });
```

`QuerySingle` maps the first row (default if absent); one scalar column can map to a primitive or concept, multiple columns to constructor arguments or writable properties by name ignoring case. `Run` gives the driver cursor; with `graph.Session` use `graph.Parameters(new { code })` to convert concepts and bind the namespace. The injected session is read-only in intent. For application-owned graph writes use `await using var session = factory.Open(AccessMode.Write);` with `IGraphSessionFactory`; never mutate projection output.

For Chronicle graph views the server must support `COLLECT` subqueries. Reference `Cratis.Arc.Neo4j.Chronicle`, register `arc.WithNeo4j().WithNeo4jGraphViews()`, and declare the shape against the projected node and edge types:

```csharp
[ViewOf<Depot>]
public record DepotSummary(DepotId Id, string Name);

[ReadModel, ViewOf<Route>]
public record RouteSummary(RouteId Id, [Follows<StopsAt>] IReadOnlyList<DepotSummary> Stops);
```

Inject `IGraph graph`; `await graph.Nodes<RouteSummary>().Where(r => r.Id, id).FirstOrDefault()` reads one route. Use `WhereRelated<DepotSummary>(r => r.Stops, s => s.Where(d => d.Id, depotId)).ToList()` on the root selection for routes with a matching stop. `[FromEdge]` on a related-view member reads an edge property. Check the known root, direction and projected keys before changing a view with no stops. Finite view traversals read eventually consistent data, not command invariants.

To specify graph readers without a server, reference `Cratis.Arc.Neo4j.Testing` in the specification project. `var graph = services.UseGraphSessionSubstitute();` replaces `IGraphSession` and `IGraphSessionFactory.Open`; `graph.Returns("MATCH (d:Depot)", "North")` answers any query of that row type whose Cypher contains the fragment (ignoring case); unmatched queries return no rows. Assert on `graph.Executions` (Cypher plus the bound parameters, concepts unwrapped and `namespace` included); set `Namespace`, `DatabaseName`, `DatabaseMode` or `AccessMode` when the code depends on them. `Run` and `Session` throw on the substitute, so keep mapped reads on `Query`/`QuerySingle`. `services.UseGraphSession(session)` installs your own `IGraphSession`; for graph views, `services.UseGraphSubstitute()` from `Cratis.Arc.Neo4j.Chronicle.Testing` replaces `IGraph`.
