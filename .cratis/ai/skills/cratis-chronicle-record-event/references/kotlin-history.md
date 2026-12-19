<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/kotlin-history.md -->
# History and bootstrap with Kotlin

## Correct, close and transfer

Prefer an ordinary append to the same source for a later business correction. When the correction must link to a specific position, declare which type it compensates:

```kotlin
@EventType @CompensationFor(ParcelWeighed::class)
data class WeighingWithdrawn(val reason: String)

val correction = log.compensate(position, WeighingWithdrawn("Scale calibration"),
    CompensateOptions(tags = listOf("calibration")))
```

Inspect `correction` like any append. The original remains; the kernel supplies its route and subject. Compensation options accept correlation ID, occurrence time, causation and plain tags, not a replacement route.

```kotlin
when (val closed = log.completeStream("Inspection", visitId)) {
    is CompleteStreamResult.Success -> recordClosure(closed.sequenceNumber)
    CompleteStreamResult.AlreadyCompleted -> reportAlreadyClosed()
    CompleteStreamResult.DefaultStreamCannotBeCompleted -> rejectRoute()
}
val reason = RedactionReason("Erasure request")
log.redact(position, reason) // one position
// Alternatively, by source, optionally narrowed by registered type:
log.redactForEventSource(parcel.raw, reason, listOf(ParcelWeighed::class))
val jobId = log.copyForEventSource(parcel.raw, replacementId, listOf(ParcelWeighed::class))
```

Redaction is irreversible. Omitting the type list for source redaction or copy selects all types. Track the returned copy job; submission alone is not completion.

## Import historical facts

Use `imports.ImportOptions` and `eventSequences.EventForEventSourceId`. Preserve original provenance where known. Import assigns destination positions; it is not one atomic batch.

```kotlin
val entry = EventForEventSourceId(parcel.raw, weighed, occurred = measuredAt,
    correlationId = originalCorrelation, causedBy = originalActor, causation = originalCauses,
    generation = originalGeneration, sourceSequenceNumber = originalPosition,
    idempotencyKey = externalRecordId)
val result = log.import(sequenceOf(entry), ImportOptions(onInvalid = OnInvalidEvent.Skip))
result.rejections.forEach { report(it.index, it.eventType, it.reasons) }
```

Pass a `Sequence` or `Flow`, optionally a progress collector. Reject invalid events by default; skip only when partial history is acceptable. Inspect `state`, `isSuccess`, `failureReason`, `eventsStaged`, `eventsCommitted`, `alreadyAppended`, `rejectedCount` and `firstSequenceNumber`/`lastSequenceNumber`. Rejection indices count from zero across chunks. Reuse stable entry keys for repeat imports.

```kotlin
val session = log.beginImport(ImportOptions(maxEventsPerChunk = 250))
try {
    saveImportId(session.importId)
    session.add(entries)
    val outcome = session.complete()
    inspect(outcome)
} finally {
    session.close()
}
```

Alternatively `beginImport(savedId)` reattaches. Skip the first `session.eventsAcknowledged` entries of the identical ordered input before `add` on reattach. `add` accepts `Flow`, `Sequence` or `Iterable`; collect `session.progress` for kernel counts. `close()` releases local resources without abandoning an open import; use `abandon()` to stop it deliberately, not to roll back durable events. `ImportOptions.importId` supplies a stable session identity. Session failures throw: `ImportCouldNotBegin` (cannot start or reattach, for example an unknown ID or another sequence), `ImportChunkRefused` (the kernel refused a whole chunk), `ImportWasAbandoned` (use after `abandon()`) and `ImportsNotSupported` (the kernel has no import support). Defaults: wait for commit, four chunks in flight, five chunk attempts, no client event-count cap. Tune `maxChunksInFlight`, `maxChunkAttempts` and `maxEventsPerChunk` for load; `waitForCommit = false` can return before terminal success.

## Inspect the intended history

```kotlin
val history = log.getForEventSourceIdAndEventTypes(parcel.raw, listOf(ParcelWeighed::class),
    eventStreamType = "Inspection", eventStreamId = visitId, eventSourceType = "Parcel")
val fromWrite = log.getFromSequenceNumber(position, parcel.raw, listOf(ParcelWeighed::class))
val exists = log.hasEventsFor(parcel.raw)
val tail = log.getTailSequenceNumber(parcel.raw)
val next = log.getNextSequenceNumber()
val relevantTail = log.getTailSequenceNumberForObserver(InspectionReactor::class)
```

Source reads accept optional route filters. Forward reads accept optional source and types. Compare returned `AppendedEvent.context` and serialized JSON `content` with the accepted write. Omit the source for the sequence-wide tail. Neither bounds query reserves a position; the observer-specific tail is not proof of delivery.

## Seed repeatable startup facts

```kotlin
@Seeder
class DepotSeeder : ICanSeedEvents {
    override fun seed(builder: IEventSeedingBuilder) {
        builder.forEventSource("north", listOf(DepotOpened(), BayAdded("A")))
        builder.forEventType(BayAdded::class, "south", listOf(BayAdded("B")))
        builder.forNamespace("demo").forEventSource("sample", listOf(DepotOpened()))
    }
}
```

Use registered event types and `io.cratis.chronicle.seeding` declarations. Discovery runs seeders; `store.seeding.seed(DepotSeeder())` submits one explicitly. Unscoped entries apply to all namespaces, including future ones. Preserve intended counts: reconciliation avoids adding matching seeded occurrences again. Removing a declaration does not remove recorded events.
