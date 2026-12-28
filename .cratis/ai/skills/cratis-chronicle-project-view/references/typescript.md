<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/typescript.md -->
# Projections in TypeScript

## Contents

- Default path
- Projection-level decorators
- Property decorators
- Joins, children, nested objects and removal
- Fluent builder
- Read and observe
- Operate
- Not supported in this SDK
- Variants
- Graph projections

Unless noted, imports come from `@cratis/chronicle`. Names in the examples (`Order`, `OrderPlaced`, `LineAdded`) are illustrative; use the application's own domain language.

## Default path

Install `@cratis/chronicle`, `@cratis/fundamentals` and `reflect-metadata` in the Node service. Import `reflect-metadata` first in the entry point. Use the project's single decorator mode: Chronicle supports both, one mode applies to the whole project, and standard decorators are the default. In standard mode, declare event and read-model members as public fields with `@field(Type)`; a field whose default value is a string, number, boolean or class instance is inferred; a field without a default, or with `null` or a plain object as default, needs `@field`, and an array needs its element type (`@field(Array, { genericArguments: [Item] })`). Use legacy mode only when types rely on constructor parameter properties, and then enable `experimentalDecorators` and `emitDecoratorMetadata` together; in legacy mode member types are resolved from the emitted metadata, and `@field(Type)` also works. In standard mode a model-bound read model whose mappings are all on properties registers on import only with a class-level mapping decorator such as `@fromEvent(...)`; otherwise match its module with a discovery pattern, or register the class explicitly before `getEventStore(...)`. Export decorated artifacts from modules loaded before store discovery. For example, with a local development kernel and compiled modules under `dist`:

```typescript
import 'reflect-metadata';
import { ChronicleClient, ChronicleOptions } from '@cratis/chronicle';

const client = new ChronicleClient(ChronicleOptions.development({ discoveryPatterns: ['dist/**/*.js'] }));
const store = await client.getEventStore('fulfillment');
```

Decorate the read model; discovery registers its mapping.

```typescript
import { eventType, fromEvent, removedWith } from '@cratis/chronicle';

import { field } from '@cratis/fundamentals';

@eventType() export class OrderPlaced { @field(String) customerId = ''; @field(String) reference = ''; }
@eventType() export class OrderShipped { @field(String) carrier = ''; }
@eventType() export class OrderCancelled {}

@fromEvent(OrderPlaced)
@fromEvent(OrderShipped)
@removedWith(OrderCancelled)
export class Order {
    id = '';
    customerId = '';
    reference = '';
    carrier = '';
}
```

The instance key is the event source id. `@fromEvent` copies event fields to same-named model fields (AutoMap). Read with `await store.readModels.findInstanceById(Order, orderId)`, which returns null when the instance does not exist.

## Projection-level decorators

| Decorator | Effect |
|---|---|
| `@fromEvent(Event)` | Create or update from the event with AutoMap. Options: `{ key: 'field' }` (key from an event field), `{ constantKey: 'summary' }` (one shared instance), `{ parentKey: 'field' }` (on a child class). |
| `@removedWith(Event, key?, parentKey?)` | Remove the instance in this scope. Put child removal on the child class, not the parent. |
| `@removedWithJoin(Event, key?)` | On a child class, remove matching children across parents. |
| `@tag('operations')` / `@tags('operations', 'fulfillment')` | Label the definition, not an input filter. |
| `@eventSequence('name')` | Read another event sequence than the event log. `@eventLog` states the default explicitly. |
| `@passive` | Compute on read, store nothing. Reads only the stream whose event source id is the requested key; never combine with `key` or events from other sources. |
| `@notRewindable` | Mark non-rewindable; not an observer replay interlock. |
| `@noAutoMap` | On the class: only explicit mappings run. On a field: keep that field out of AutoMap. |
| `@index()` | On a field: index it in the sink. |

A custom read-model identifier is `static readonly readModelId = 'orders'` on the class.

## Property decorators

| Decorator | Effect |
|---|---|
| `@setFrom(Event)` | Set from the same-named event field; `@setFrom(Event, 'other')` when names differ; `@setFrom(Event, { eventPropertyName: 'other', setOnce: true })` keeps the first value. |
| `@setValue(Event, value)` | Set a constant; `null` clears. |
| `@setFromTemplate(Event, '${first} ${last}')` | Set a string from text with `${...}` event-value interpolations; write the template in plain quotes, without the outer backticks. `{ setOnce: true }` keeps the first value. Fluent: `set(m => m.name).toTemplate('...')`. |
| `@setFromContext(Event, 'occurred')` | Set from event context; also takes an accessor `c => c.occurred` or `{ contextProperty, setOnce }`. |
| `@addFrom(Event, 'field')`, `@subtractFrom(Event, 'field')` | Add or subtract a numeric event field; the name defaults to the model field. |
| `@increment(Event)`, `@decrement(Event)`, `@count(Event)` | Plus one, minus one, count. A second argument is a constant key for one shared instance. |
| `@clearWith(Event)` | On a nullable field: set it to null. On a nested class: clear the parent's nested field. |
| `@fromEvery(property?, contextProperty?)` | Set on every event type the projection already handles. |
| `@fromAllEvents(property?, contextProperty?)` | Subscribe to every type in the sequence. `@fromAll` is instead a restricted alias of `@fromEvery`. |

```typescript
export class OrderLedger {
    id = '';

    @setFrom(OrderPlaced, { setOnce: true })
    reference = '';

    @setFromContext(OrderPlaced, 'occurred')
    placedAt: Date = new Date(0);

    @setValue(OrderPlaced, 'open')
    @setValue(OrderCancelled, 'cancelled')
    status = '';

    @count(OrderHeld)
    timesHeld = 0;

    @fromEvery(undefined, 'occurred')
    lastChanged: Date = new Date(0);
}
```

A property decorator subscribes to its event by itself; `@fromEvent` is needed only for AutoMap or a non-default key.

## Joins, children, nested objects and removal

```typescript
import { childrenFrom, clearWith, fromEvent, join, nested, removedWith } from '@cratis/chronicle';
import { field } from '@cratis/fundamentals';

@removedWith(LineRemoved, 'lineId', 'orderId')
export class OrderLine {
    lineId = '';
    quantity = 0;

    title = '';
}

@fromEvent(OrderHeld)
@clearWith(OrderReleased)
export class Hold { reason = ''; }

@fromEvent(OrderPlaced)
export class OrderDetails {
    id = '';
    customerId = '';

    @join(CustomerRegistered, 'customerId', 'name')
    customerName = '';

    @childrenFrom(LineAdded, { key: 'lineId', identifiedBy: 'lineId', parentKey: 'orderId' })
    @field(Array, { genericArguments: [OrderLine] }) lines: OrderLine[] = [];

    @field(Hold) @nested
    hold: Hold | null = null;
}
```

- `@join(Event, on, eventPropertyName)`: `on` names the model field holding the other source's id; the joined event matches by its event source id. For child enrichment use the fluent child join below, not `@join` on a child property. A join never creates an instance. Two joined event types need a field each: see [join precedence](join-precedence.md).
- `@childrenFrom(Event, options)`: `key` (event field identifying the child, default event source id), `identifiedBy` (child field holding the identity), `parentKey` (event field selecting the parent), `prepend`, `orderBy`, `orderByDescending`, `childType`. Default: append. Choose one ordering per collection; ordering affects insertion, not later updates. Declare the element type with `@field(Array, { genericArguments: [Child] })`.
- `@nested` marks one optional object; its class carries `@fromEvent` and `@clearWith`.

## Fluent builder

Use instead of the model-bound definition, with an undecorated model of the same shape. Bind the actual constructor for model-based lookups; TypeScript erases the generic. In the example the line events are appended to the order's own event source, so the event source id selects the parent. Decorate the class with `@projection()`; the id defaults to the class name, so pass the previous id before renaming: `@projection('orders')`. `@projection(id, ReadModel, 'sequence')` also states the read model and event sequence.

```typescript
import { IProjectionBuilderFor, IProjectionFor, projection } from '@cratis/chronicle';

@projection('order-details', OrderDetails)
export class OrderDetailsProjection implements IProjectionFor<OrderDetails> {
    define(builder: IProjectionBuilderFor<OrderDetails>): void {
        builder
            .from(OrderPlaced)
            .join(CustomerRegistered, j => j.on(m => m.customerId).set(m => m.customerName).to(e => e.name))
            .children<OrderLine>(m => m.lines, c => c
                .identifiedBy(l => l.lineId)
                .from(LineAdded, f => f.usingKey(e => e.lineId))
                .join(LineDescribed, j => j.set(l => l.title).to(e => e.title))
                .removedWith(LineRemoved, r => r.usingKey(e => e.lineId)))
            .nested<Hold>(m => m.hold, n => n.from(OrderHeld).clearWith(OrderReleased))
            .removedWith(OrderCancelled);
    }
}
```

| Group | Methods |
|---|---|
| Root only | `fromAll`, `fromEventSequence`, `containerName`, `notRewindable`, `passive`, `variantOf(identity, m => m.id)`, `entersOn(Event, key?)` |
| Any scope | `from`, `join`, `fromEvery`, `removedWith`, `removedWithJoin`, `children`, `nested`, `autoMap`, `noAutoMap`, `withInitialValues(() => model)` |
| Keys in `from` / `join` | `usingKey`, `usingKeyFromContext`, `usingConstantKey`, `usingCompositeKey(k => k.set(x => x.a).to(e => e.a))`, `usingParentKey`, `usingParentKeyFromContext`, `usingParentCompositeKey`, `usingConstantParentKey` |
| Properties | `set(...)` / `setOnce(...)` then `to`, `toValue`, `toTemplate`, `toEventSourceId`, `toEventContextProperty('occurred')`, `toCausedBy()`; `add(...).with`, `subtract(...).with`, `increment`, `decrement`, `count`; `setThisValue()` for a child that is the value itself |
| Dictionary entries | pass a key as second argument to `set`, `setOnce`, `add`, `subtract`, `increment`, `decrement`, `count`: an event accessor `e => e.category`, `DictionaryKey.fromEventContext('occurred')` or `DictionaryKey.causedBy(...)`; `removeKey(m => m.dict, key)` removes an entry |
| Children | `identifiedBy`, `prepend`, `orderBy`, `orderByDescending`, `fromEventProperty(e => e.item)`; inside `from`: `addChild(m => m.tags, e => e.tag)` or `addChild(m => m.items, c => c.identifiedBy(...).usingKey(...))` |
| Nested | `clearWith(Event)` |
| `fromEvery` | `set`, `setOnce` (to `to`, `toEventContextProperty`, `toEventSourceId`, `toCausedBy`), `count` / `increment` / `decrement` keyed by a context property, `excludeChildProjections()` |
| `fromAll` | `set`, `setOnce`, `count`, `increment`, `decrement` |
| `removedWith` | `usingKey`, `usingKeyFromContext` |
| `removedWithJoin` | `usingKey`; do not rely on `on` (not transmitted) |

For example, for a separate model `StationTotals` with number-valued dictionary `counts`, create a stored summary keyed by station and count arrivals by route:

```typescript
await store.projections.registerFor(StationTotals, b => b
    .containerName('station-totals')
    .withInitialValues(() => new StationTotals())
    .from(ArrivalLogged, f => f.usingKey(e => e.stationId)
        .increment(m => m.counts, e => e.route))
    .from(RouteWithdrawn, f => f.usingKey(e => e.stationId)
        .removeKey(m => m.counts, e => e.route)));
```

`withInitialValues` captures the instance when defining the projection. For a composite key, e.g. `f.usingCompositeKey<PlatformKey>(k => k.set(x => x.station).to(e => e.stationId).set(x => x.platform).to(e => e.platform))`; build composite parent keys the same way. `DictionaryKey.fromEventContent` is the explicit equivalent of a dictionary event accessor. In a configured `addChild`, `usingKeyFromContext` and `usingParentKeyFromContext` select context-based keys.

## Read and observe

| Call on `store.readModels` | Returns |
|---|---|
| `findInstanceById(Model, key)` | The instance or null. `getInstanceById` is the form for a model that must exist. |
| `getInstances(Model)` | All instances; `getInstances(Model, 100n)` bounds the number of events, not rows. |
| `materialized.getInstances(Model, skip, take)` | A stored page (skip 0, take 50 by default). |
| `materialized.observeInstances(Model, skip, take)` | Async iterable of the page on each change. |
| `watch(Model)` | Async iterable of changesets (`key`, `readModel`, `removed`, `changeType`). |
| `createWatcher(Model, { signal })` | A watcher with `subscribed`, `onResubscribed` and `dispose`; use it when missed changes after a reconnect must be re-queried. |
| `getSnapshotsById(Model, key)` | The instance grouped by correlation, with the events that caused it. |

For session reads pass `sessionId` after the key to `getInstanceById` or `findInstanceById`; `await store.readModels.dehydrateSession(sessionId, Order, orderId)` frees the session state, not the row. For protected fields from external sink reads, authorize first, then `await store.readModels.release(Order, row)` or `releaseMany(Order, rows)`. `releaseDocument(Order, document)` uses raw `__subject` / `__subjects` metadata and returns a new schema-shaped document without those keys.

A successful append does not mean the read model is updated. When a caller needs the change immediately:

```typescript
const appended = await store.eventLog.append(orderId, event);
if (!appended.isSuccess) throw new Error('Order event not appended');
const completion = await appended.waitForCompletion();
if (!completion.isSuccess) throw new Error('Observer did not complete');
const order = await store.readModels.findInstanceById(Order, orderId);
```

In an Arc application these are different tools (see `cratis-arc-expose-query`). `ChronicleReadConsistency.Immediate` is a read mode only for passive model-bound projections; it is rejected for active ones. A command's `completionTimeoutMs` opts it into waiting for observer completion after the append; the wait also blocks on observers that do not handle the appended events.

For a readiness barrier, start consuming the watcher, await `watcher.subscribed` before appending and `watcher.dispose()` in `finally`. `resume: true` reconnects but does not replay missed updates; registering an `onResubscribed` callback also enables resume. `maxBuffered` sets a fail-on-overflow limit rather than default backpressure.

## Operate

For manual startup choose `await store.projections.registerModelBound(Order)` or `await store.projections.registerFor(Order, b => b.from(OrderPlaced), 'orders')`, not competing definitions. Discover variants together instead. `hasFor(id)` and `hasForModel(Order)` test local registration. The kernel applies an accepted registration in the background and the client waits for it; `ProjectionRegistrationNotApplied` means the kernel accepted the definition but could not apply it. Read its message, correct the definition and restart; do not retry unchanged.

`store.projections`: `replay(projectionId)`, `replayForModel(Model)`, `getStateFor(projectionId)`, `getStateForModel(Model)`, `getFailedPartitionsForModel(Model)`, `getProjectionIdFor(Model)`, `registerModelBound(Model)` for a model discovery cannot see, and `query(declaration, eventSequenceId?)` for a bounded ad-hoc declaration query that stores nothing. The result’s `readModelEntries` are JSON strings; a preview stops at 1,000 matching events. Register graphs and query the graph sink instead. In text, set `automap` or `no automap` in a join’s `with` block to override its scope. Keep the declaration as the source of truth; code generation loses the override.

To inspect without registering, `await store.projections.query('projection OrdersPreview\n  from OrderPlaced')` infers the target; `projection OrdersPreview => Order` selects a registered shape instead. Inspect the returned entries rather than querying the sink.

## Not supported in this SDK

- No decorator for set-from-event-source-id, container name, initial values, composite index, named sink, composite child key or excluding a field from projection. Use the fluent builder for event source id, container name and initial values.
- `removedWith` in the builder has no parent-key method; use the child-class decorator when removal needs an event field for the parent. Use a query DTO for query-only fields and manage compound/directional indexes in the sink. For composite child identity use the fluent key builder.
- `store.projections.fastForward(id)` or `fastForwardForModel(Model)`, like `await store.observers.fastForward(observerId)`, deliberately skips work, not a repair. For ordinary recovery diagnose failed partitions before replaying.
- No per-stream lookup, projection generation-delivery switch or enriched fold-result API here (to publish output as events, see `@publishTo` in the publish-contract skill). Use an ordinary source-keyed model for a single stream, or the owning service for specialized folds/publications. A typed event generation is not a delivery-mode switch.
- A display lookup or session is not concurrency protection. Guard a decision with `store.decisionReads` (see the protect-decision skill) or delegate it to the service that owns it.
- No materialized-window reactor option: use `materialized.observeInstances` for live pages or `@readModelReactor(Order)` with `added`, `modified` or `removed` methods for change notifications. No general whole-collection observable: page explicitly.
- No graph `forEach` builder or typed traversal execution. Model one relationship per input or change the input shape; query the graph sink with its driver.
- Sinks: the client option `defaultSinkTypeId` (MongoDB) and `defaultGraphSinkTypeId` (Neo4j) choose the default sink types; a named sink per read model cannot be declared here.

Specify a projection with `ReadModelScenario`; `cratis-specifications-exercise-backend` teaches it.

## Variants

Choose variant shapes for mutually exclusive stages of one keyed entity. Assume `IssueCreated`, `PullRequestCreated`, `BuildCompleted` and `TitleChanged` are registered events, and append them under the same work item source ID.

```typescript
import { entersOn, fromEvent, globalFor, setFrom, variantOf } from '@cratis/chronicle';

export class WorkItem {} // identity only, not a read model

@variantOf(WorkItem, 'id')
@entersOn(IssueCreated)
@fromEvent(IssueCreated)
export class BacklogItem {
    id = '';
    title = '';
}

@variantOf(WorkItem, 'id')
@entersOn(PullRequestCreated)
@fromEvent(PullRequestCreated)
@fromEvent(BuildCompleted)
export class PullRequestItem {
    id = '';
    title = '';

    @setFrom(PullRequestCreated)
    pullRequestUrl = '';

    @setFrom(BuildCompleted)
    buildStatus = '';
}

@globalFor(WorkItem)
export class WorkItemTitleMapping {
    @setFrom(TitleChanged)
    title = '';
}
```

Discover both shapes and the shared mapping. Fields set by the shared mapping must exist on each variant. Registration fails with `VariantMustDeclareEntersOnEvent` for a variant without `@entersOn` and `GlobalHandlerPropertyNotOnVariant` for a shared field a variant lacks. A `@globalFor` class is merged into its variants, never registered as a projection of its own. Non-entry events update an existing row only. In a disposable namespace append `IssueCreated`, then `BuildCompleted`, and wait for delivery before asserting no `PullRequestItem` exists. Append `PullRequestCreated` then another `BuildCompleted`; confirm the row now exists with the new status.

## Graph projections

Import the graph decorators from `@cratis/chronicle`. Give each participating class the same `@graph('Organization')`. On a person node, use `@node()`, `@nodeFrom(PersonRegistered, { key: 'personId' })` and one `@graphKey()` field. Declare the group node with its own key. On the membership class, use `@edge('MEMBER_OF')`, `@edgeFrom(MemberAdded, { sourceKey: 'personId', targetKey: 'groupId' })`, and `@edgeSource(Person)` / `@edgeTarget(Group)` on the endpoint fields. Use `@edgeRemovedWith(MemberRemoved, { sourceKey: 'personId', targetKey: 'groupId' })` to remove that relationship without deleting either node. Do not decorate a graph element as a document read model.

Node lifecycle: `@nodeFrom(PersonRenamed, { key: 'personId', updateOnly: true })` changes an existing node; `constantKey` instead selects one shared node. `@nodeRemovedWith(PersonRemoved, { key: 'personId', detach: true })` deletes the node and its incident edges. For parallel memberships give the edge one `@graphKey()` and supply `identity: 'membershipId'` on both create and removal. Store edge properties with e.g. `@setFromContext(MemberAdded, 'occurred')` or `@count(MemberAdded)`; nested objects and set-once mappings are not graph fields.

For separate mapping, declare `@graphProjection('Organization')` on a class implementing `IGraphProjection`; inside `define(b: IGraphProjectionBuilder)`:

```typescript
b.node(Person, n => n.identifiedBy(p => p.id)
    .from(PersonRegistered, f => f.usingKey(e => e.personId))
    .from(PersonRenamed, f => f.usingKey(e => e.personId).onlyWhenExisting().set(p => p.name).to(e => e.name))
    .removedWith(PersonRemoved, r => r.usingKey(e => e.personId).detach()))
 .node(Group, n => n.identifiedBy(g => g.id).from(GroupCreated, f => f.usingKey(e => e.groupId)))
 .edge(Membership, Person, Group, m => m.named('MEMBER_OF').identifiedBy(x => x.id)
    .from(MemberAdded, f => f.usingSourceKey(e => e.personId).usingTargetKey(e => e.groupId)
        .usingIdentity(e => e.membershipId).set(x => x.since).toEventContextProperty('occurred'))
    .removedWith(MemberRemoved, r => r.usingSourceKey(e => e.personId).usingTargetKey(e => e.groupId)
        .usingIdentity(e => e.membershipId)));
```

Both node and edge event handlers also accept `set(...).toValue(...)`, `add(...).with(...)`, `subtract(...).with(...)`, `increment`, `decrement` and `count`.

View definitions describe traversals locally; `store.graphs.viewDefinitions` does not register or execute them. For example:

```typescript
@graph('Organization') @viewOf(() => Group)
class MembershipSummary {
    @viewKey() id = '';
    @viewProperty('name') title = '';
    @fromEdge() since = new Date(0);
}
@graph('Organization') @viewOf(() => Person)
class PersonMemberships {
    @viewKey() id = '';
    @follows(() => Membership, () => MembershipSummary) groups: MembershipSummary[] = [];
}
```

Supply `{ name: '...' }` to `viewOf` for an explicit view name. `follows` also takes an edge name; pass `{ cardinality: GraphViewCardinality.One }` for a nullable single relation, or `direction: GraphEdgeDirection.Incoming` / `Outgoing` to resolve ambiguous orientation. Edge fields belong on the relation target.

Include the graph artifacts in client discovery before connecting. Check `eventStore.graphs.failures` and `eventStore.graphs.registrations`; these verify the definition, not graph state. Neo4j is the default. For a disposable kernel, set `defaultGraphSinkTypeId: WellKnownSinks.InMemoryGraph` in `ChronicleOptions`. The Node SDK does not run graph-view reads and has no `GraphScenario`; use Neo4j and its driver to prove creation, removal and replay.
