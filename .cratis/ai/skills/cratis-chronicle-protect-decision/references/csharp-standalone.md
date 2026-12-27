<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp-standalone.md -->
# Guard a standalone append

- [`csharp-standalone-owner.md`](csharp-standalone-owner.md) — read when completing as owner or running a nested invocation under the frame.


Choose this path for a writer outside the Arc command pipeline. Use the same `IEventStore` (including namespace) for the decision and write. Import `Cratis.Chronicle`, `Cratis.Chronicle.Events`, `Cratis.Chronicle.EventSequences` and `Cratis.Chronicle.ReadModels`. Here `source` is the trip's `EventSourceId`, and the enclosing method returns `Task<bool>`:

```csharp
var stock = await eventStore.GetDecisionReads().GetDetached<TripCapacity>(source.Value);
if (!stock.IsProtected || stock.Instance is not { Available: > 0 }) return false;

var result = await eventStore.EventLog.AppendMany(
    [new EventForEventSourceId(source, new SeatReserved())],
    guardedBy: [stock]);
return result.IsSuccess;
```

The detached read alone doesn't guard a write: the append must carry it. To distinguish a stale decision from other failures, inspect `result.GetDecisionConflicts([stock])`. Read again and re-evaluate the rule before attempting another append.

## Keep nested appends inside the transaction or receipt

In a custom owner, open `IUnitOfWork.RefuseImmediateAppends()` before invoking callbacks. A native immediate append throws `ImmediateAppendRefused` before transport, even through an already captured sequence. The refusal lasts until the owning frame is disposed, not merely until commit. This is separate from read protection. Only the first frame in the flow owns completion: a nested acquisition, or one opened when read protection or a commit owner already exists, only refuses. Calling `Commit` or `Rollback` on such a frame, or opening a refusal for a different unit while one is active, throws `ImmediateAppendRefusalRequiresOwner`: complete through the frame or owner that started the unit.

```csharp
var captured = eventStore.EventLog;
var unit = eventStore.UnitOfWorkManager.Begin(correlationId);
using var refusal = unit.RefuseImmediateAppends();
unit.UseEffectReceipt(key, response);
await captured.Transactional.Append(source, fact);
await refusal.Commit();
// Inspect the unit’s commit result before reporting success.
```

This example assumes no existing completion owner or enforced reads. If the unit already has a completion owner, keep that path and hold the refusal frame through completion. Borrowers may stage events but must not commit or roll back. In a spec, capture the sequence before opening the frame; attempt an immediate append through it, assert refusal with no write, then verify the transactional fact and receipt commit together. Check the refusal still holds between commit and disposal.

## Acquire the read

Use the configured `Cratis.Chronicle` client with discovered event and model types, connected to the kernel. `var reads = eventStore.GetDecisionReads();` selects this store and namespace. Start with `reads.Admit<TripCapacity>()`: check `IsAdmitted` and `Reason`. `reads.Describe<TripCapacity>()` also lists `EventTypes` and `UsesPinnedGenerationDelivery`. Neither operation contacts the kernel. The same key-only API admits deterministic source reducers without event filters or constructor dependencies other than logging; generation delivery and dispatch must cover every fetched event.

- `await reads.Get<TripCapacity>(source.Value)` enrolls on the current unit; without a unit use `GetFor<TripCapacity>(unit, source.Value)` or the detached path above.
- For a declared stream on an `IEventSource` definition, annotate a source-keyed projection model with `[Cratis.Chronicle.ReadModels.EventStream<Trip>("Departures")]`. It is implicitly passive. Events lacking the declared source type are outside both fold and guard.
- Check `reads.AdmitForStream<DepartureCapacity>()`. Call `await reads.GetFor<DepartureCapacity>(unit, source, streamType, streamId, sourceType)` with the declared stream and source types. `Get` and `GetDetached` accept the same route without `unit`. For an ordinary stream-scoped projection the source type is optional; pass it if it bounds the decision. Never pass an all-stream selector.
- `unit.AddDecisionRead(read)` enrolls a detached result; `unit.HasEnrolledDecisionReads` reports enrollment, not ownership. To validate with no events, commit the enrolled unit or call `await eventStore.EventLog.AppendMany([], guardedBy: [read])`. Treat `DecisionReadValidateOnlyNotSupported` as failure, not success.
- A reactor that decides on detached reads returns `new EventsWithDecisionReads(events, guardedBy: [read])` (`Cratis.Chronicle.EventSequences`; at least one read). Chronicle appends the events guarded by those reads; on conflict the handler fails and is redelivered, so it reads again and can suppress the duplicate.
- A refused read throws `DecisionReadRefused`; its `Reason` (`DecisionReadRefusalReason`, table below) names the cause. That is not a racing append. On conflict `GetDecisionConflicts` identifies the model and key; conflicting event type and position are optional, especially when several reads share a predicate.

### Hierarchical models

`Admit<T>()` accepts two hierarchies; older clients refuse both. Every routing key below is empty or `$eventSourceId` unless stated.

- **Nested objects:** a root keyed by its source may hold nested objects at any depth.
- **Direct child collections:** only when the root maps no events, properties or nested objects of its own. The parent key is the source; a child key may also be a plain event property path. Keep one key per event type and use an event type in only one collection. A child may hold nested objects.

Everything else is refused: a root with its own events and a child collection, grandchildren, a collection inside a nested object, a join at any level, an all-events mapping on a child or nested object, a graph, and any hierarchy in a stream-scoped read. For a parent with its own events, project the children into a separate model without root events and append their events to the parent's source.

Upgrade **every** kernel node to at least the client's version before relying on a hierarchical read. The client checks only the node it is connected to, and an older node can return a cleared nested object as still set while the guard passes.

### Refusal reasons

`Admit` and `Describe` report shape reasons without contacting the kernel; a read can add the runtime ones. Fix the cause; never fall back to a stored view.

| `Reason` | Cause and fix |
| --- | --- |
| `Reducer`, `ReducerDependencies`, `ReducerFilters`, `ReducerGeneration` | The model is reduced and the reducer is not admitted: it is not a discovered reducer class, has constructor dependencies beyond `ILogger<T>`, filters its events, or a handled event's declared generation is unavailable or was revised to another generation. |
| `AmbiguousProjection`, `NotEventLog`, `Join`, `Hierarchy`, `OpenEndedEventTypes`, `Derivatives`, `FromEventProperty` | Projection shape: not exactly one projection for the model, another sequence, a join, a hierarchy outside the [admitted shapes](#hierarchical-models), all-events subscription, derived event types, or routing by an event property. Give the decision its own flat event-log projection. |
| `NotEventSourceKeyed`, `KeyConversion`, `NoEventTypes`, `UnsupportedEventTypeId` | The model is not keyed by the raw event source ID, its key schema converts the ID to another type, or there is no finite encodable set of event types to guard. |
| `InvalidKey` | The key must be one event source ID: not empty, not a wildcard, no `#`, no surrounding whitespace. For a `Guid`-keyed model pass canonical lowercase `D` form; source IDs are assumed to have been written in that form. |
| `FoldIncomplete`, `ReducerDispatchIncomplete` | The fold did not reach the latest matching event, or the reducer did not dispatch every fetched event. Do not decide on the partial state; read again. |
| `DefinitionMissing` | The kernel lists no read-model or projection definition for the client's identifiers: wait for the client's artifact registration to complete, in this store. |
| `DefinitionMismatch` | The kernel's definition differs from the client's (or is listed more than once): another deployment registered a different shape. |
| `ReadModelRequiresStreamScope`, `StreamKeyRequiresStreamScope`, `StreamKeyRequiresExplicitStreamId`, `AllStreamsNotSupported`, `StreamScopeDoesNotMatchReadModel` | The stream read was called wrongly: use the stream read with the declared stream type, an explicit stream ID and the declared source type; never the all-streams selector. |
| `StreamScopeNotSupported` | Stream-scoped reads are unavailable here, so repeating the call cannot succeed. A reducer-built model never supports them: read a projection-built model instead. For a projection, the reader or kernel did not acknowledge the stream scope: run against a kernel and reader that support it. Fall back to a source-wide read only if guarding the whole source still expresses the rule. |
| `GenerationDeliveryNotSupported` | The decision fold cannot honor a projection pinned to an event generation; use compatibility delivery for that projection. |

A definition refusal is not remembered: the read re-checks once before refusing, the next read checks again, and agreement is re-established after every connect or disconnect. Once the matching definition is registered, reads recover without restarting the application.

## Not supported in this SDK

- Stream-scoped reducer decisions: use an admitted stream-scoped projection or decide over the whole source with a source reducer.
- Joining, hierarchical, payload-keyed or open-ended projection decisions: remodel the facts into finite source-keyed histories and guard each dependency; do not substitute a materialized query.
- A protected decision spanning stores, namespaces or sequences: route the intent to an owner with one atomic decision boundary.
