<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-graphs.md -->
# Graph projections in C#

## Contents

- Model-bound graph
- Fluent graph
- Rules
- Sink
- Views
- Specify a graph

Graph attributes live in `Cratis.Chronicle.Projections.Graphs`, view attributes in `Cratis.Chronicle.Graphs`.

## Model-bound graph

```csharp
[Graph("Organization")]
[Node]
[FromEvent<PersonRegistered>]
[RemovedWith<PersonRemoved>(detach: true)]
public record Person([Key] Guid PersonId, string Name);

[Graph("Organization")]
[Node]
[FromEvent<GroupCreated>]
public record Group([Key] Guid GroupId, string Name, [Increment<MemberAdded>] [Decrement<MemberRemoved>] int MemberCount);

[Graph("Organization")]
[Edge("MEMBER_OF")]
[EdgeFrom<MemberAdded>(sourceKey: nameof(MemberAdded.PersonId), targetKey: nameof(MemberAdded.GroupId))]
[EdgeRemovedWith<MemberRemoved>(sourceKey: nameof(MemberRemoved.PersonId), targetKey: nameof(MemberRemoved.GroupId))]
public record MemberOf(
    [Source<Person>] Guid PersonId,
    [Target<Group>] Guid GroupId,
    [SetFromContext<MemberAdded>(nameof(EventContext.Occurred))] DateTimeOffset Since);
```

Node and edge properties map by name or with `SetFrom`, `SetFromContext`, `Increment`, `Decrement`, `Count`, `AddFrom`, `SubtractFrom`. The node key is the event source id unless `[FromEvent<>]` names an event property. Without `[Graph]` the graph is named after the assembly's root namespace.

## Fluent graph

```csharp
[Graph("Organization")]
public class OrganizationGraph : IGraphProjection
{
    public void Define(IGraphProjectionBuilder builder) => builder
        .Node<Person>(n => n
            .IdentifiedBy(p => p.PersonId)
            .From<PersonRegistered>()
            .RemovedWith<PersonRemoved>(b => b.Detach()))
        .Node<Group>(n => n.IdentifiedBy(g => g.GroupId).From<GroupCreated>())
        .Edge<MemberOf, Person, Group>(e => e
            .From<MemberAdded>(b => b
                .UsingSourceKey(x => x.PersonId)
                .UsingTargetKey(x => x.GroupId)
                .Set(m => m.Since).ToEventContextProperty(c => c.Occurred))
            .RemovedWith<MemberRemoved>(b => b.UsingSourceKey(x => x.PersonId).UsingTargetKey(x => x.GroupId)));
}
```

| Builder | Methods |
|---|---|
| Node | `IdentifiedBy`, `From<TEvent>` (`UsingKey`, `OnlyWhenExisting`), `RemovedWith<TEvent>` (`UsingKey`, `Detach`) |
| Edge | `Named(type)`, `IdentifiedBy`, `From<TEvent>` and `RemovedWith<TEvent>` (`UsingSourceKey`, `UsingTargetKey`, `UsingIdentity`) |
| Mappings in `From` | `Set`/`Add`/`Subtract` followed by `ToEventProperty`, `ToEventContextProperty` or `ToValue`; `Increment`, `Decrement`, `Count` |

## Rules

- A node has exactly one `[Key]`. Properties are primitives or arrays of primitives; model an object as its own node and connect it with an edge.
- An edge is identified by type, source and target, so one edge of a type exists between two nodes. Add a `[Key]` member and the `identity:` argument (or `UsingIdentity`) on every mapping only when parallel edges are meaningful.
- An edge creates missing end nodes bare; the node mapping completes them later.
- Removing a node that still has edges fails unless `detach` is set.
- Replay rebuilds counters from zero and deletes what the replay did not write again.

## Sink

Graphs go to the default graph sink, Neo4j. Choose a named sink with `[Sink("name")]` on the graph projection, or on every node and edge of a model-bound graph; differing names within one graph fail with `GraphHasConflictingSinks`. For development and specs set `options.DefaultGraphSinkTypeId = WellKnownSinkTypes.InMemoryGraph`.

## Views

A view reads the graph back as a typed model anchored at one node.

```csharp
[ViewOf<Person>]
public record PersonWithGroups([Key] Guid Id, string Name, [Follows<MemberOf>] IReadOnlyList<GroupMembership> Groups);

[ViewOf<Group>]
public record GroupMembership(Guid Id, string Name, [FromEdge] DateTimeOffset Since);

var engineers = await graph.Nodes<PersonWithGroups>()
    .WhereRelated<GroupMembership>(_ => _.Groups, groups => groups.Where(_ => _.Name, "Engineering"))
    .ToList();
```

- `[Follows<TEdge>]` follows an edge to another view; pass `GraphViewDirection.Outgoing` or `Incoming` when source and target are the same node type.
- `[FromEdge]` reads a property of the followed edge; `[FromNode("property")]` reads a differently named node property.
- `IGraph.Nodes<TView>()` takes `Where`, `WhereRelated`, `ToList`, `FirstOrDefault`. Clauses select roots only; a relation always holds every related item. A view cannot contain itself.
- `IGraph` is provided by the host package that reaches the graph store, and by `GraphScenario` in specs.

## Specify a graph

`GraphScenario` (`Cratis.Chronicle.Testing.Graphs`) runs the graph against the in-memory graph sink: `await scenario.Append(personId, new PersonRegistered(...))`, then `scenario.Node<Person>(personId)`, `scenario.Edge<MemberOf>(personId, groupId)`, `scenario.Edges<MemberOf>()` and `scenario.Graph.Nodes<TView>()`.
