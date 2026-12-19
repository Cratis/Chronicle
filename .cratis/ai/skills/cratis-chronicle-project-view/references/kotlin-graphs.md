<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/kotlin-graphs.md -->
# Graph projections in Kotlin

Use `io.cratis.chronicle.projections.graphs.*`, the document mapping annotations in `io.cratis.chronicle.projections`, and `io.cratis.chronicle.keys.Key`. Define nodes and relationships rather than nesting one document in another:

```kotlin
@Graph("Dispatch") @Node @FromEvent(DepotOpened::class)
data class Depot(@Key val depotId: String, val name: String)

@Graph("Dispatch") @Node @FromEvent(VanRegistered::class)
data class Van(@Key val vanId: String)

@Graph("Dispatch") @Edge("BASED_AT")
@EdgeFrom(VanAssigned::class, sourceKey = "vanId", targetKey = "depotId")
@EdgeRemovedWith(VanReleased::class, sourceKey = "vanId", targetKey = "depotId")
data class BasedAt(@EdgeSource(Van::class) val vanId: String,
                   @EdgeTarget(Depot::class) val depotId: String)
```

Register graph classes together via discovery or `store.projections.register(Van::class, Depot::class, BasedAt::class)`. Do not mark graph elements as document read models. Each node needs one key. Source ID is the default; set `key = "depotId"` on `FromEvent` when that payload field identifies the node. For parallel relationships give the edge one `@Key` and use `identity = "assignmentId"` consistently on creation and removal. Edge removal leaves endpoints; `@RemovedWith(DepotClosed::class, detach = true)` on a node also removes its incident edges.

For existing-only updates or separate mapping code use a `@Graph("Dispatch")` class implementing `IGraphProjection`. Inside `override fun define(builder: IGraphProjectionBuilder)`:

```kotlin
builder.node(Depot::class) { n ->
    n.identifiedBy(Depot::depotId).from(DepotOpened::class)
        .from(DepotRenamed::class) { it.onlyWhenExisting().set(Depot::name).toProperty("label") }
        .removedWith(DepotClosed::class) { it.detach() }
}
builder.edge(BasedAt::class, Van::class, Depot::class) { e ->
    e.from(VanAssigned::class) { it.usingSourceKey("vanId").usingTargetKey("depotId") }
        .removedWith(VanReleased::class) { it.usingSourceKey("vanId").usingTargetKey("depotId") }
}
```

Define every endpoint node. Use `usingKey("depotId")` in node creation or removal to override the source ID. On an edge, `named("BASED_AT")` overrides its type; `identifiedBy` declares the edge identity member and `usingIdentity("assignmentId")` selects its event value. Node and edge `from` both accept `set("since").toEventContextProperty("occurred")`, `toProperty`, `toEventSourceId`, `toValue`, `add("load", "weight")`, `subtract`, `increment("visits")`, `decrement` and `count`. Use only members declared on the element.

Declare result shapes separately: `@ViewOf(Depot::class) data class DepotSummary(@Key val id: String, val name: String)`; on a `@ViewOf(Van::class)` view, add `@Follows(BasedAt::class) val depots: List<DepotSummary>`. Specify `FollowDirection.Outgoing` or `Incoming` when direction is ambiguous; use a nullable view rather than a list for one optional target. `@FromEdge("since")` reads a declared edge property on the target view. Supply `name` on `ViewOf` when the view needs an explicit name.

Neo4j is the default graph sink. For disposable storage configure `withDefaultGraphSinkTypeId(WellKnownSinkTypes.IN_MEMORY_GRAPH)`. Verify assignment creates a relationship with the intended direction and release removes only that relationship.

Declaration errors are thrown at registration: `NodeMustHaveExactlyOneKey`, `EdgeMustHaveOneSourceAndOneTarget`, `EdgeCanHaveOnlyOneIdentifyingKey`, `NestedObjectInGraph` (properties must be primitives or collections of primitives), `GraphElementCannotBeReadModel` (a node or edge also marked as a read model) and `UnknownGraphEventProperty`. A view that breaks a rule throws a subtype of `InvalidGraphView`; its `reason` names the rule and `view` the class.


**Not supported in this SDK:** graph collection expansion, typed traversal execution and in-process graph scenarios. Supply individual relationship events, query the Neo4j sink with Cypher, and test against a running kernel.
