<!-- cratis-ai-managed: skills/cratis-chronicle-reduce-state/references/kotlin.md -->
# Fold read-model state in Kotlin

## Contents

- Registration and routing
- Passive and bounded reads
- Batch alternative
- Operations
- Definition errors
- Not supported in this SDK

Use the `io.cratis:chronicle` client with a connected event store. Put the event, model and separate reducer in the application's discovered packages. Names are illustrative.

```kotlin
import io.cratis.chronicle.events.EventContext
import io.cratis.chronicle.events.EventType
import io.cratis.chronicle.observation.Reducer
import io.cratis.chronicle.readModels.ReadModel

@EventType data class SlotReserved(val reservation: String)
@EventType data class ReservationCancelled(val reservation: String)
@ReadModel data class Slot(val id: String, val reservation: String)

@Reducer(id = "slot-occupancy")
class SlotReducer {
    fun reserved(e: SlotReserved, state: Slot?, ctx: EventContext): Slot =
        Slot(ctx.eventSourceId, e.reservation)

    // Null removes this slot's stored model; a cancellation naming another reservation is a no-op.
    fun cancelled(e: ReservationCancelled, state: Slot?): Slot? =
        if (state?.reservation == e.reservation) null else state
}
```

Use public regular or `suspend` member functions; the first parameter's `@EventType`, not the function name, selects the handler. Use the event alone for complete replacement, add nullable state for an incremental fold, and optionally add `EventContext` after state for envelope data such as `sequenceNumber`. Return the whole model. Returning `null` removes the stored instance for that source; the next event for it arrives with `null` state and creates the model again. Return the incoming state for a deliberate no-op. Keeping an explicit "vacant" row instead is a domain choice, not an SDK requirement.

## Registration and routing

Automatic registration is on by default. Use `options.withArtifactsFrom("example.slots")` to scope discovery, or supply `artifacts = KnownClientArtifacts(SlotReserved::class, ReservationCancelled::class, Slot::class, SlotReducer::class)` in `ChronicleOptions` rather than scan. For a manually wired reducer, with event types registered, call `store.reducers.register(SlotReducer())` from a coroutine; it returns the observation `Job`. Do not also auto-register the reducer. The instance is shared across sources; inject only dependencies safe for concurrent deterministic use. `ChronicleOptions.artifactActivator` creates each discovered reducer once, at registration; replace it to resolve reducers from a dependency container. It is not invoked per delivery.

The observer ID defaults to the reducer class's simple name; the model ID defaults to the model's simple name (override with `@ReadModel(id = "slots")`). Active maintenance reads the event log unless you set `@Reducer(eventSequence = "dispatch")`; a nonempty observation `@EventSequence("dispatch")` takes precedence. There is no `@EventLog` or `@EventStore` annotation: a reducer that names no sequence already reads the event log. All handlers group by event source ID. `@ContextKey` has no effect; for a different key use a projection: `@FromEvent(key = …)` on a model-bound projection for a key in the payload, or the key in a projection builder.

Apply observation annotations to the reducer class as needed:

- `@GenerationDelivery(EventGenerationDelivery.Pinned)` pins the reducer to a generation (needs a kernel that supports pinning).
- `@Tag("operations", "capacity")` labels the observer; repeat for more labels. It doesn't filter.
- `@FilterEventsByTag("confirmed")` admits tagged input. Repeat for multiple tags, but passive local reads require **all** declared tags; use one tag when active/passive parity matters.
- `@EventSourceType("slot")` and `@EventStreamType("booking")` constrain producing source and stream types independently; by default neither restricts input. Each configured category must match.

## Passive and bounded reads

`store.readModels.getInstanceByKey(Slot::class, "S-12")` reads active state from storage. For on-demand folding mark `Slot` with `@Passive` (`io.cratis.chronicle.readModels`) or declare `@Reducer(isActive = false)`; either registers a local passive fold in this client. Register the reducer in the process doing the read. The same lookup folds that key's matching history, starting with null. `store.readModels.getInstances(Slot::class, eventCount = 20)` folds the first 20 matching events **across sources**, in sequence order before grouping, not 20 per slot. Omit the count for all events. This bounds the fold, not the history fetch.

## Batch alternative

Replace all per-event methods with **one** public batch method. Repeat `@Observes` for each admitted event class. `EventBatch` contains ordered `(event, context)` entries for this source; the optional third argument describes the enclosing delivery page.

```kotlin
@Observes(SlotReserved::class)
@Observes(ReservationCancelled::class)
fun fold(batch: EventBatch, previous: Slot?, page: BatchContext): Slot? {
    var slot = previous
    for ((event, ctx) in batch) {
        slot = when (event) {
            is SlotReserved -> Slot(ctx.eventSourceId, event.reservation)
            is ReservationCancelled -> if (slot?.reservation == event.reservation) null else slot
            else -> error("Unexpected slot event")
        }
    }
    return slot
}
```

Use `page.origin` or `page.isReplay` for instrumentation; `page.partitions`, `eventCount`, `firstSequenceNumber`, `lastSequenceNumber`, and nullable `deadline` describe delivery, not domain facts. Throw on an invalid transition or call `batch.fail(ctx, error)` with a `Throwable`; `batch.fail(ctx.eventSourceId, error)` marks the partition from its first entry. On a deferrable page `batch.defer(ctx, java.time.Duration.ofSeconds(5))` requests retry; the partition overload accepts the source ID instead. The earliest reported outcome wins and no partial model is published. Passive folds and non-page deliveries turn deferral into failure. `@Reducer(maxConcurrency = 4)` bounds concurrent partitions per page; zero uses available processors, negative values are invalid.

## Operations

After `store.awaitRegistration()`, use `store.observers.getAll().find { it.id == "slot-occupancy" }` for running state and last handled/next sequence numbers. Registration is not a catch-up barrier. Inspect `store.failedPartitions.getFor(SlotReducer::class)` and, after fixing the cause, `store.failedPartitions.retry(SlotReducer::class, "S-12")`. Only to abandon pending work, use `store.observers.fastForward(SlotReducer::class)` and inspect its result; it does not rebuild state.

## Definition errors

Registration rejects a mis-shaped reducer; fix the class instead of catching.

| Exception | Cause |
| --- | --- |
| `ObserverHasNoHandlers` | No handler found: usually a missing `@EventType` on the event or a non-public method |
| `InvalidHandlerSignature` | First parameter is an event, but another parameter is one the client cannot supply |
| `ObservesOnlyOnBatchMethods`, `BatchContextOnlyForBatchMethods` | `@Observes` or `BatchContext` on a per-event handler |
| `BatchMethodObservesNothing`, `BatchMethodObservesUnknownEventType` | A batch method without `@Observes`, or naming a class without `@EventType` |
| `InvalidBatchMethod` | A batch method with an unsupported parameter or return type |
| `ReducerHasMoreThanOneBatchMethod`, `ReducerMixesBatchAndPerEventMethods` | More than one batch method, or a batch method next to per-event handlers |
| `PartitionNotInBatch` | `fail`/`defer` called for a source the batch holds no events for (thrown while handling) |

## Not supported in this SDK

- No self-reducing model declaration: put handlers on a separate `@Reducer`.
- No reducer source-store selector: subscribe separately and select the receiving inbox sequence. No alternate grouping key: use a projection for different keys.
- No definition-version marker: register the intended event types and arrange replay operationally after changing semantics.
- No per-reducer event-count, byte-size or delay setting for pages: tune partition concurrency instead.
- No reducer replay begin/end callbacks, delivery middleware pipeline or per-delivery activation: use batch origin for diagnostics and give the single reducer instance its dependencies when it is created.
- No reducer-service replay command or wait-for-checkpoint helper: request rebuild through operational tooling and inspect progress and failures with the observer services.
