<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/kotlin.md -->
# Record events with Kotlin

## Contents

- Record one fact
- Routing, context and batches
- Build, stage or observe writes
- Schedule a later fact
- Payload value types
- Not supported in this SDK

Use `io.cratis:chronicle` against a running kernel, or inject `IEventStore` from the Spring Boot starter. Names below are illustrative. In a standalone host, keep the client for the application lifetime and close it on shutdown. From a suspend function:

```kotlin
val client = ChronicleClient(ChronicleOptions.fromConnectionString(connectionString))
val store = client.getEventStore("Dispatch", namespace)
store.awaitRegistration()
val log = store.eventLog
```

Discovery and registration are enabled by default; include the annotated classes in the configured client artifacts. With automatic registration disabled, call `store.registerAll()` yourself. Use `store.getEventSequence(EventSequenceId(sequenceId))` only for a deliberately different sequence.

## Record one fact

```kotlin
@EventType
data class ParcelWeighed(val grams: Int)

data class ParcelId(val raw: String) : EventSourceId {
    override fun value(): String = raw
}

val parcel = ParcelId("P-17")
val result = log.append(parcel, ParcelWeighed(420))
if (!result.isSuccess) {
    handleRefusal(result.constraintViolations, result.concurrencyViolation, result.errors)
    return
}
val position = result.sequenceNumber
```

Import `events.EventType` and `concepts.EventSourceId` / `concepts.append` under `io.cratis.chronicle`; a plain `String` needs no append extension. With `@EventType` alone, the default, the ID is the simple class name and the generation is 1. Pass `id = "..."` only to keep a stored ID stable across a class rename, to resolve a name collision, or to match an ID another system publishes. Use `@EventType(id = "parcel-weighed", generation = 2)` with a migration for a breaking shape; `@EventType(tombstone = true)` declares a terminal fact, not erasure or a write guard.

## Routing, context and batches

```kotlin
@EventSource(name = "Parcel", description = "Dispatch parcel",
    concurrency = [ConcurrencyDimension.EventSourceId, ConcurrencyDimension.EventStreamType],
    streams = [EventStream("Inspection", "Inspection visits")])
class ParcelEventSource

val options = AppendOptions(eventStreamId = visitId, occurred = measuredAt,
    subject = recipientId, correlationId = workflowId, causation = causes, tags = listOf("recheck"))
val recorded = log.appendThroughEventSource(ParcelEventSource::class, parcel.raw,
    ParcelWeighed(428), eventStream = "Inspection", options = options)
```

**Continue an earlier client's route.** `null` or `""` route fields leave the route to the kernel (`Default`/`All`/`Default`). To keep appending to a history that an earlier client release wrote with its old defaults, pass all three fields:

```kotlin
val legacy = AppendOptions(eventSourceType = "Default", eventStreamType = "Default", eventStreamId = sourceId)
log.append(sourceId, event, legacy)
log.appendMany(sourceId, events, legacy)   // single-source appendMany applies the route to every event
val entries = events.map { EventForEventSourceId(sourceId, it,
    eventSourceType = "Default", eventStreamType = "Default", eventStreamId = sourceId) }
log.appendMany(entries)
```

Without `correlationId` an append uses the calling thread's ambient id (`correlationIdManager`), and a thread with none gets a generated id that is stored on that thread, so later appends on the same (pooled) thread reuse it until `correlationIdManager.clear()`. In suspending or multi-threaded code capture the id where the work enters and pass `AppendOptions(correlationId = id)` on each append; the explicit id wins and leaves the ambient value unchanged.

Import declarations from `eventSources` and the extensions and options from `eventSequences`. `store.eventSources` (root package extension) exposes `all`, `getFor(ParcelEventSource::class)` and `getFor("Parcel")`. Name defaults to class name minus `EventSource`. Use `appendManyThroughEventSource` for a declared same-source batch. A route is checked before anything is sent and throws: `UnknownEventSource` (definition not registered), `EventStreamDoesNotBelongToEventSource` (stream not declared on it) or `EventRoutingContradictsEventSource` (an explicit `eventSourceType` or `eventStreamType` differs from the definition). Fix the route rather than dropping the definition. Alternatively pass `eventSource` and `eventStream` in options, or use free-form `AppendOptions(eventSourceType = "Parcel", eventStreamType = "Inspection", eventStreamId = visitId)` for an externally owned route.

Occurrence is an `Instant`, not a sequence position. Append subject defaults to source ID. Ordinary writes take the actor from `identity.identityProvider.currentIdentity` (system by default); prefer the host's authenticated identity scope. Nonempty causation overrides ambient causation. Use one correlation ID and one causation chain per batch. Entries of one `appendMany` that declare different causation chains throw `CausationDiffersAcrossBatch`: split the batch or leave causation unset.

```kotlin
val scope = ConcurrencyScope(previousTail, eventSourceId = true)
val oneSource = log.appendMany(parcel.raw, facts, AppendOptions(concurrencyScope = scope))
val entries = listOf(EventForEventSourceId(parcel.raw, weighed, subject = recipientId),
    EventForEventSourceId(containerId, loaded, tags = listOf("dispatch")))
val mixed = log.appendMany(entries, concurrencyScopes = mapOf(parcel.raw to scope), correlationId = workflowId)
```

Each call submits one ordered batch; inspect every `AppendResult` before using positions. Plain, undeclared append does not protect an earlier read. For guards see `cratis-chronicle-protect-decision`.

## Build, stage or observe writes

```kotlin
val ops = log.operations().withCorrelationId(workflowId).withCausation(causes)
ops.forEventSourceId(parcel.raw) { withConcurrencyScope(scope); append(weighed) }
ops.forEventSourceId(containerId) { append(loaded) }
val entriesToReview = ops.getEventsToAppend() // getAppendedEvents() gives just the payloads
val results = ops.perform() // or ops.clear() to discard pending entries
```

Import `eventSequences.operations.operations`. For deferred writes use `val unit = store.unitOfWorkManager.begin()`, stage via `log.transactional.append(parcel.raw, weighed)` or `appendMany`, then `unit.commit()` and check `unit.isSuccess`, `getConstraintViolations()`, `getConcurrencyViolations()` and `getAppendErrors()`. Alternatively `unit.rollback()` before completion. Staged success has no assigned position; without a current unit the transactional facade writes immediately. `unitOfWorkManager.current` throws `NoUnitOfWorkHasBeenStarted` when none is active; test `hasCurrent` first. The ordinary log is always immediate.

- **One thread per unit:** the current unit is tracked per thread. `transactional` stages only on the thread that began the unit; on any other thread, including a coroutine that resumed on another dispatcher thread, it uses that thread's current unit, if there is one, and appends immediately when there is none. Begin, stage, commit and inspect on one thread, for example inside one `runBlocking` block without switching dispatcher.
- **Atomic per run, not per unit:** `commit()` appends in staging order, one atomic batch per run of consecutive events with the same sequence, source ID and options, one batch after another. A unit that stages for several sources is not atomic across them: an earlier batch stays appended when a later one is rejected, and `isSuccess` is then false. One source alone is not enough: staging for it again after another source, or with different options, starts a new batch. When all-or-nothing matters, stage one unbroken run with the same sequence, source ID and options.

The Spring request filter commits after the chain returns unless already completed. If the HTTP result promises persistence, commit the existing `store.unitOfWorkManager.current` and inspect it **before** sending the response; do not begin a second unit. Collect `log.appendOperations.collect { batch -> batch.forEach { inspect(it.context, it.event, it.result) } }` in a separate coroutine for client instrumentation, not durable delivery.

For corrections, imports, reads and seeding see [History and bootstrap](kotlin-history.md).

## Schedule a later fact

A schedule is stored intent: Chronicle appends the event once, as the identity that scheduled it, when it is due, so no timer or poller is needed. Nothing takes a sequence number or reaches an observer before then, and an event type with personal or protected data is rejected.

```kotlin
val scheduled = log.scheduleAppend("trial:${vessel.raw}", endsAt, vessel.raw, TrialExpired(endsAt))
if (!scheduled.isScheduled) return reject(scheduled.errors)
```

- The key comes from the business meaning and is unique in the sequence: scheduling a pending key replaces it, the same content again changes nothing. `ScheduleAppendOptions` carries routing, tags, subject, causation and `occurred`.
- To record the fact and its due follow-up together, use `log.appendManyWithSchedules(events, listOf(ScheduledEvent(key, due, EventForEventSourceId(...))))`: both exist or neither. Check `isSuccess`; errors starting with `SchedulesDelivering` mean a key is being delivered right now and the call can be retried. There is no fallback to two calls.
- `log.cancelScheduledAppend(key).isCancelled` says the event will never be appended; a `DELIVERING` or `DELIVERED` status means it is too late. `getScheduledAppend(key)` and `getScheduledAppends(eventSourceId, state, limit)` read schedules, earliest due first.
- Every call throws `ScheduledAppendsNotSupported` before sending anything when the kernel does not advertise the capability (`scheduled-appends`, and `append-with-schedules` for `appendManyWithSchedules`); `log.supportsScheduledAppends` reports the first. Schedules are not staged in a unit of work.

## Payload value types

| Value | Stored as | Rule |
| --- | --- | --- |
| Enum | Its zero-based ordinal (a number) | Only add constants **at the end**; reordering or inserting changes the meaning of stored events. Names stored earlier are still read |
| `UUID`, `Instant`, `OffsetDateTime`, `ZonedDateTime`, `LocalDateTime`, `LocalDate`, `LocalTime`, `Duration`, `BigDecimal` | Typed values | Use these types, not strings, so sinks store typed values |
| `Point(longitude, latitude)`, `LineString(points)`, `Polygon(LinearRing(points), holes)` from `io.cratis.fundamentals.geospatial` | GeoJSON | Longitude comes first. A hand-written coordinate class is stored as a plain object and is not indexed geospatially |
| A concept (`ConceptAs<T>`) | The wrapped value | Safe to adopt on an existing property; the stored shape does not change |
| A class with its own serializer that writes another shape | Whatever it writes | Declare `@JsonSchemaType(String::class)` (`io.cratis.chronicle.schemas`) with the written type, or values will not round-trip. Pointing it at the class itself throws `SelfReferencingJsonSchemaType` |

The same rules apply to read models and reducer state.

## Not supported in this SDK

- Event-property subject derivation: `@Subject` serves read models; set `AppendOptions.subject` for an event.
- Static event tags, named tags, tag scopes/enrichers and audience declarations: pass ordinary `tags` for plain selection; enforce audience access in the owning service. No serialization-time payload provider: construct shared facts explicitly.
- Ordinary keyed append, prepared append and prepared-content verification: import keys are not normal append keys. Reconcile uncertain writes in the original history; if ambiguous, escalate rather than retry blindly.
- Waiting for observers from an append result: use a durable reactor or check the dependent read model separately.
- Position revision: append a correcting fact or declared compensation. No scope-based conditional completion, closure inspection or manual reopening: delegate those operations to a capable owning service.
- No metadata-only, erased-properties, paged or latest-first sequence read: use filtered forward reads when appropriate, otherwise query a purpose-built read model. No routed seed-entry builder: use ordinary routed writes for operational setup requiring explicit routes.
