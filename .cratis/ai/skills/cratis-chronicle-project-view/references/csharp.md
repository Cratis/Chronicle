<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp.md -->
# Projections in C#

- [`csharp-registration.md`](csharp-registration.md) — read when diagnosing a definition, setting projection-level options, or registering and identifying a projection.
- [`csharp-storage.md`](csharp-storage.md) — read when reads happen during a replay, adding indexes or choosing a sink.


Names in every example (`Order`, `OrderPlaced`, `LineAdded`, `CustomerRegistered`) are illustrative; use the application's own domain language and its own value types instead of the primitives shown.

## Designing the read model

Design the read model from the read it serves, before choosing attributes or the fluent builder.

- **One read model per read task.** A list gets a flat row per item, a detail view one document with its children embedded, a dashboard pre-aggregated values. Build them as separate read models from the same events. Share one read model only when its consumers need the same fields and the same freshness.
- **One read model per screen that needs facts to agree.** Projections advance independently, so two stored read models need not reflect the same position in the event sequence. Do not combine two of them in a query and assume they agree: project one read model that carries everything the screen needs.
- **No normalising in a constructor or property initializer.** A read through `IReadModels` and a read through the storage driver (`IMongoCollection<T>`) do not construct the type the same way, and the stored value can replace an initializer's result. Put defaults in the projection (`[SetValue]`, `WithInitialValues`) and validate before the event is appended.
- **A missing child collection.** Creating the root never writes a child collection: the field is absent until the first child is added, and holds `[]` after the last child is removed. When no value is stored, `IReadModels` returns an empty collection for a non-nullable member of a supported collection type and null for a nullable one; a stored `[]` is returned as `[]` for both. Strings, dictionaries and custom collection types the reader cannot construct are not filled. Declare the member non-nullable unless "never had children" must differ from "now empty". Arc's MongoDB conventions give a supported non-nullable collection on a `[ReadModel]` type read through `IMongoCollection<T>` the same empty collection, unless the type opts out of that convention or the member declares its own default; a filter that runs in the sink must still match both the absent field and `[]`.
- **A type used only as a child or nested object has no lookup of its own.** It is part of its parent's document. Read the parent and select the child, or declare a separate read model.

## Default path

Reference `Cratis.Chronicle` in the server project and connect the host to the intended event store and namespace. Keep the event and model types visible to discovery.

Declare the mapping on the read model with model-bound attributes. The client discovers any type that carries a projection attribute; no marker attribute and no registration call is needed.

```csharp
using System;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.ModelBound;

[EventType] public record OrderPlaced(Guid CustomerId, string Reference);
[EventType] public record OrderShipped(string Carrier);
[EventType] public record OrderCancelled;

[FromEvent<OrderPlaced>]
[FromEvent<OrderShipped>]
[RemovedWith<OrderCancelled>]
public record Order([Key] Guid Id, Guid CustomerId, string Reference, string? Carrier);
```

- The instance key is the event source id of the event. `[Key]` marks the member that holds it.
- AutoMap copies every event property to the read-model member with the same name. `OrderShipped` updates only `Carrier`.
- `[RemovedWith<OrderCancelled>]` deletes the instance whose key is the event source id.

Read it with `IReadModels` (`eventStore.ReadModels`): `GetInstanceById<Order>(orderId)` returns the instance or null. See [reading and operating](csharp-reading.md).

## Common mistakes

- Put model-bound mappings on the read model; do not also register a separate builder for it.
- Use a materialized projection for joins across sources, not a passive projection.

## Not supported in this SDK

- Filtering projection input by event metadata (`[FilterEventsByTag]` is for reactors and reducers) — select declared event types, or give the filtered subset its own producer.
- Event-target preview or enumeration as documents — consume the destination sequence instead.
- Per-stream materialization or collection reads of a stream-scoped model — query a specific source and stream, or design a separate materialized collection.
- A global (cross-namespace) projection — a projection declared with this SDK is namespace-scoped: each namespace has its own instances, and no attribute or builder method changes that. A `Global` definition already stored in an event store writes one instance shared by all namespaces; a graph target stays in the observing namespace. On the MongoDB sink the shared instance is protected against concurrent namespaces only when the read model is keyed by the event source id and maps event properties alone (a counter, a latest value); with another key, a join, children or removal, updates can be lost and the kernel logs a warning. Neither a `Global` nor a `Both` definition can be replayed from a namespace (see Replay in `SKILL.md`). Separately, when a changed `Global` definition needs a rebuild, the kernel records a replay recommendation instead of scheduling the replay; a change that needs no rebuild gives no recommendation.
- Model-bound equivalents of every fluent operation — use the fluent builder for the exceptions in the model-bound reference.

## Where the rest is

- [Model-bound attributes](csharp-model-bound.md): every attribute for mapping, keys, joins, children, nested objects, removal and variants.
- [Fluent builder](csharp-fluent.md): `IProjectionFor<T>` and every builder method, including dictionaries, composite keys and child operations that have no attribute.
- [Reading and operating](csharp-reading.md): `IReadModels`, watching, snapshots, replay, state, ad-hoc queries, waiting.
- [Graph projections](csharp-graphs.md): nodes, edges, views.

A request for a **declarative projection** means the fluent `IProjectionFor<T>` form, not model-bound attributes. Otherwise choose the fluent builder when the read model cannot carry the mapping: the type is shared or owned elsewhere, or the mapping needs a dictionary entry, a composite root key, `FromEventProperty`, `AddChild`, initial values or a container name. A read model has one builder, a projection or a reducer: do not declare both styles for the same type.

Specify a projection with `ReadModelScenario<T>` from the testing package; `cratis-specifications-exercise-backend` teaches it.
