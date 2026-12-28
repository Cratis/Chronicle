<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/kotlin.md -->
# React to a committed fact in Kotlin

## Contents

- Register and deliver one notice
- Select inputs and replay behavior
- Resolve arguments and wrap invocations
- Return derived facts
- Process a page instead
- Inspect progress or react to view changes
- Definition errors
- Not supported in this SDK

## Register and deliver one notice

Use the connected `IEventStore` for the owning store and namespace. Names are illustrative. Here `Carrier` is an application dependency whose `notifyOnce` records a structured key atomically with issuing the notice.

```kotlin
import io.cratis.chronicle.events.EventContext
import io.cratis.chronicle.events.EventType
import io.cratis.chronicle.observation.*

@EventType
data class ParcelDispatched(val trackingCode: String)

@Reactor(id = "carrier-notices")
@StartAtTail
@OnceOnly
class CarrierNotices(private val carrier: Carrier) {
    suspend fun dispatched(event: ParcelDispatched, context: EventContext) {
        val key = listOf("carrier-notices", context.eventStore, context.namespace,
            "event-log", context.eventSourceId, context.sequenceNumber.toString(), "notice")
        carrier.notifyOnce(key, event.trackingCode)
    }
}
```

Use the host's artifact registration/activator to supply the dependency. If registering explicitly instead, call `store.eventTypes.register(ParcelDispatched::class)` followed by `store.reactors.register(CarrierNotices(carrier))` in suspending startup code. Do not register a discovered reactor again. Registration returns a long-lived `Job`, not a readiness signal. Keep the service alive. Confirm the subscription is running before a live-only test append; use a bounded wait. Interrupt acknowledgement after acceptance and verify one notice on retry. Let errors and cancellation escape.

A public plain or suspending method binds by its first `@EventType` argument, not its name. The optional `EventContext` carries routing, position, timestamp, causation and correlation. The registered instance is reused. The ID defaults to the simple class name; pin its deployed value before renaming. `@StartAtTail` skips history only for a new checkpoint; without it the reactor catches up. `@OnceOnly` excludes explicit replay, not retries; omit both annotations for a replayable historical consumer.

## Select inputs and replay behavior

- The default sequence is the event log. Use `@Reactor(eventSequence = "dispatch-feed")` for a named sequence; a nonempty class-level `@EventSequence("dispatch-feed")` takes precedence. Forwarded facts arrive in `inbox-<source store>`: select it explicitly (`@Reactor(eventSequence = "inbox-dispatch")`), because this SDK neither infers it nor provisions forwarding. Register exactly one forwarding subscription with a stable ID for that source, and the producer must publish to its outbox (see `cratis-chronicle-publish-contract` where installed). Include that sequence rather than `"event-log"` in the receipt key.
- `@Tag("operations", "delivery")` labels the observer for inspection (`@Tag` is repeatable; `@Tags` is its container). To filter inputs instead, repeat `@FilterEventsByTag("priority")` for each accepted tag (any match). Combine with `@EventSourceType("parcel")` and/or `@EventStreamType("dispatch")` when those dimensions must also match. Without filters, all matching event types qualify.
- On a replayable reactor, mark just a live method `@OnceOnly` to skip it on replay. Alternatively declare `@Replay fun rebuild(event: ParcelDispatched) { index.restore(event) }`: it replaces the normal method for this type during replay, or binds a replay-only type. Without an override the ordinary non-excluded method runs.
- Implement `ICanBeNotifiedAboutReplay` and declare `fun replayBegan(context: ReplayContext) { index.begin(context.partition) }` and/or `fun replayEnded() { index.flush() }`. Both may suspend and either may take `ReplayContext` (observer, partition, sequence number). Notifications bracket flagged deliveries; no events means no notifications.
- Pin the declared generation with `@GenerationDelivery(EventGenerationDelivery.Pinned)` on the class (needs a kernel that supports pinning).

## Resolve arguments and wrap invocations

For a registered `@ReadModel` type, `fun dispatched(event: ParcelDispatched, parcel: ParcelView?)` uses the built-in `ReadModelArgument` to fetch by `context.eventSourceId`. Allow missing or lagging state. For a different key available only in the payload, look up the model in the handler. For context-derived arguments, supply a discoverable `IReactorMethodArgumentResolver`; for example implement `canResolve(parameter: KParameter) = parameter.type.classifier == Depot::class` and `suspend fun resolve(parameter: KParameter, context: EventContext): Any? = depots.forSource(context.eventSourceId)`. Custom resolvers precede the model fallback.

For tracing, supply a discoverable `IReactorMiddleware` with `override suspend fun beforeInvoke(context: EventContext, event: Any) { trace.start(context) }` and `override suspend fun afterInvoke(context: EventContext, event: Any) { trace.finish(context) }`. Entered middleware unwinds in reverse order even on failure; do not rely on thread affinity across suspension.

## Return derived facts

Register every output event type just as for inputs. A bare registered event targets the triggering source on the event log. For multiple outputs return a `List` in stable order; use `io.cratis.chronicle.eventSequences.EventForEventSourceId` to change routing:

```kotlin
fun dispatched(event: ParcelDispatched, context: EventContext) = listOf(
    TrackingActivated(event.trackingCode),
    EventForEventSourceId("carrier-audit", DispatchLogged(context.eventSourceId),
        eventSourceType = "carrier", eventStreamType = "audit",
        eventStreamId = "dispatch", subject = context.subject)
)
```

The wrapper also accepts tags, occurrence time, causation and event source/stream descriptors. No reactor-level output-stream default is needed: set output routing on each wrapper. `Unit` or `null` means no append. Null elements and values without `@EventType` are ignored, not dispatched as commands. Multiple surviving events use one `appendMany`; rejected appends fail handling. This operation cannot commit a carrier request atomically.

## Process a page instead

```kotlin
@Observes(ParcelDispatched::class)
@Observes(ParcelDelayed::class)
fun update(batch: EventBatch, page: BatchContext) {
    for ((event, context) in batch) {
        if (context.eventSourceId in batch.deferred || context.eventSourceId in batch.failed) continue
        when {
            index.busy(context.eventSourceId) -> batch.defer(context, java.time.Duration.ofSeconds(5))
            !index.accepts(event) -> batch.fail(context, IllegalStateException("invalid input"))
            else -> index.applyOnce(event, context, page.origin)
        }
    }
}
```

Bind each batched type to exactly one method, not also a per-event handler. Return `Unit`; use `page.isReplay`, not `@Replay`. `EventBatch` is the matching entries in sequence order; `batch.partitions` is their distinct source IDs. Optional `BatchContext` describes the whole page: observer/store/namespace/sequence, partitions, event count, first/last sequence numbers, optional deadline and origin (`Live`, `CatchUp`, `Replay`, `Retry`, or `Unknown`). Don't assume the page contains only one source.

`fail`/`defer` with a source ID instead of a context restarts at that source's first entry in the batch. The earliest reported position per partition wins. Negative delays become zero; when deferral is unavailable the report is a failure. Throwing from the method fails the participating partitions; make partial work safe to repeat.

## Inspect progress or react to view changes

Use `store.observers.getAll()` to inspect IDs, running state and last/next positions. Inspect `store.failedPartitions.getFor(CarrierNotices::class)` before `store.failedPartitions.retry(CarrierNotices::class, partition)` after repair. `store.observers.fastForward(CarrierNotices::class)` deliberately abandons pending work. ID-based retry and fast-forward take an optional sequence ID; supply it outside the event log.

If the trigger is a view change, implement `IReadModelReactor`, for example `fun removed(parcel: ParcelView?, change: ReadModelChangeset<ParcelView>) { cache.remove(change.modelKey) }`. Register via `ReadModelReactors(store.readModels, store.eventLog).register(reactor)`. Methods named `added`, `modified` or `removed` take the model or list and optionally the changeset. Removal carries no instance. Returned events target the changed key. This watch is not durable event delivery.

## Definition errors

Registration rejects a mis-shaped reactor; fix the class instead of catching.

| Exception | Cause |
| --- | --- |
| `ObserverHasNoHandlers` | No handler found: usually a missing `@EventType` on the event or a non-public method |
| `InvalidHandlerSignature` | First parameter is an event, but another parameter is one the client cannot supply |
| `EventTypeObservedByMoreThanOneMethod` | An event type reaches two methods (two batch methods, or batch plus per-event) |
| `ObservesOnlyOnBatchMethods`, `BatchContextOnlyForBatchMethods` | `@Observes` or `BatchContext` on a per-event handler |
| `BatchMethodObservesNothing`, `BatchMethodObservesUnknownEventType` | A batch method without `@Observes`, or naming a class without `@EventType` |
| `InvalidBatchMethod` | A batch method with an unsupported parameter or return type |
| `PartitionNotInBatch` | `fail`/`defer` called for a source the batch holds no events for (thrown while handling) |

## Not supported in this SDK

- No `@EventLog` or `@EventStore` annotation: a reactor without an explicit sequence already reads the event log, and a source store is never inferred. `@ContextKey` can be applied but nothing reads it, so it changes no key.
- No automatic external-store selection, dynamic callback builder or raw delegate registration: register compatible typed methods on the intended sequence; cancel the registration job to stop listening.
- No per-event activation switch, per-reactor page limits or partition parallelism setting: keep instances stateless and bound downstream work. No dedicated readiness await: inspect observer state with a timeout.
- No built-in receiver delivery key, automatic output epoch, guarded multi-target reactor return or custom return interpreter: deduplicate at the receiver, version effects deliberately, and move guarded decisions into an explicit write workflow. For operational work without a fact use an application-owned durable queue with receipts rather than returning an arbitrary object.
- No reactor replay-request or quarantine-clear operation on these services: use the owning operator tooling after diagnosis (`cratis-chronicle-inspect-observer` where installed). Fast-forward is not a substitute. For durable materialized-change processing use an event reactor on the underlying facts rather than relying on a view watch.
