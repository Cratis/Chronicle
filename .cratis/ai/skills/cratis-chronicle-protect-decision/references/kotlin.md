<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/kotlin.md -->
# Guard an append with the history used by a Kotlin decision

## Contents

- Default: read, decide, append with an explicit predicate
- Several events or dependencies
- Routing-derived checks
- Staging a guarded append in a unit of work
- Inspecting the result
- Not supported in this SDK

Use the connected store's `eventLog` (or the same `IEventSequence` for both operations) from a suspending command. Register the event types in that store. Names are illustrative.

## Default: read, decide, append with an explicit predicate

```kotlin
import io.cratis.chronicle.eventSequences.*
import io.cratis.chronicle.eventSequences.concurrency.*
import io.cratis.chronicle.events.EventType
import io.cratis.chronicle.events.EventTypeDescriptor

@EventType(id = "BayClaimed") data class BayClaimed(val van: String)
@EventType(id = "BayReleased") data class BayReleased(val van: String)

suspend fun claim(sequence: IEventSequence, bay: String, van: String): AppendResult {
    val history = sequence.getForEventSourceIdAndEventTypes(
        bay, listOf(BayClaimed::class, BayReleased::class)
    )
    val latest = history.maxByOrNull { it.context.sequenceNumber }
    val claimed = EventTypeDescriptor.parse("BayClaimed")
    require(latest == null || latest.context.eventType.id != claimed.id) { "Bay occupied" }
    val guard = ConcurrencyScopeBuilder().apply {
        withEventSourceId()
        withEventType(claimed)
        withEventTypes(listOf(EventTypeDescriptor.parse("BayReleased")))
        if (latest == null) withExpectsNoMatchingEvent()
        else withSequenceNumber(EventSequenceNumber(latest.context.sequenceNumber))
    }.build()
    return sequence.append(bay, BayClaimed(van), AppendOptions(concurrencyScope = guard))
}
```

The latest transition decides occupancy here. For a more complex rule, fold **all** its inputs and fail closed if the fold cannot complete. A successful empty read is distinct from an exception. Never fetch a newer tail after the decision. `getTailSequenceNumber(bay)` reads a source tail, not a snapshot of a previously read model.

`ConcurrencyScope(position, eventSourceId = true)` checks all event types on the append's source for events after `position`. The builder starts with an unavailable position, no source-ID restriction, no type/stream restrictions and no expected-empty assertion. `withEventType` and `withEventTypes` accumulate descriptors. Empty event types means unrestricted. To assert absence directly use `ConcurrencyScope(EventSequenceNumber.unavailable, eventSourceId = true, expectsNoMatchingEvent = true)`; combining an actual position with absence is rejected. A dimensions-only `isIncomplete` scope is not an observed boundary.

For a read confined to one classified source and stream, pass `eventSourceType`, `eventStreamType` and `eventStreamId` to the history call. Match the predicate with `withEventSourceType("Depot")`, `withEventStreamType("Shift")`, `withEventStreamId(shiftId)` and `withEventSourceId()` when scoped to the bay. The corresponding constructor fields have the same names without `with` (lower camel case). Set the routing fields in `AppendOptions` on the write: a predicate filters history, it does not route new events. Never narrow a guard beyond the read.

## Several events or dependencies

Use `sequence.appendMany(bay, changes, AppendOptions(concurrencyScope = guard))` for one source. For two source histories, pass the guards from the two reads together:

```kotlin
val results = sequence.appendMany(
    listOf(EventForEventSourceId(oldBay, released), EventForEventSourceId(newBay, claimed)),
    concurrencyScopes = mapOf(oldBay to oldGuard, newBay to newGuard)
)
```

Alternatively, import `io.cratis.chronicle.eventSequences.operations.operations` and use `sequence.operations().forEventSourceId(bay) { withConcurrencyScope(guard); append(claimed) }.perform()`. `withConcurrencyScope { ... }` accepts the same builder calls. A later real scope replaces the previous one for that source; `notSet` does not clear an existing operations scope. A map has one predicate per ID: do not overwrite a dependency to fit it.

## Routing-derived checks

For optimistic writes **not based on an earlier read**, a registered `@EventSource(concurrency = [ConcurrencyDimension.EventSourceId])` definition selected by `AppendOptions(eventSource = Depot::class)` derives a guard at dispatch. Annotation and enum are in `io.cratis.chronicle.eventSources`. Select `EventSourceType`, `EventStreamType` or `EventStreamId` in the array to include the corresponding resolved, nonempty routing values. The SDK reads the matching tail and asserts absence if empty. No dimensions (default), or none with a value, means no derived check. Distinct derived predicates for one ID in a batch raise `ConflictingEventSourceConcurrency`. An explicit scope takes precedence. `ConcurrencyScope.notSet` leaves selection to routing; `ConcurrencyScope.none` explicitly disables protection, for unconditional writes only.

## Staging a guarded append in a unit of work

Inside a current unit (`store.unitOfWorkManager.begin()`), `store.eventLog.transactional.append(bay, claimed, AppendOptions(concurrencyScope = guard))` stages the event with its options; the returned result is a placeholder, not an outcome. The scope is honoured at `unit.commit()`. Afterwards check `unit.isSuccess` and `unit.getConcurrencyViolations()`, with `getConstraintViolations()` and `getAppendErrors()` separately.

A unit is not one atomic batch. Consecutive staged events sharing sequence, source and options commit as one guarded append; each such run commits after the previous one. A conflict in a later run leaves earlier runs written. When one decision spans several sources, use the `appendMany` form with `concurrencyScopes` instead.

## Inspecting the result

Check `result.isSuccess` before acknowledging the command. `result.concurrencyViolation` gives `eventSourceId`, `expectedSequenceNumber` and `actualSequenceNumber`; on confirmed conflict, re-read and re-decide. Batch failure results expose the first returned concurrency violation, not a per-read conflict map. Inspect `constraintViolations` and `errors` separately; resolve an unknown transport outcome before retrying. Test by interleaving two claims after both empty reads: only one may succeed.

## Not supported in this SDK

- Decision-model admission/description, protected projection/reducer or per-stream model reads, detached evidence, explicit or ambient participant enrollment and decision-read refusal diagnostics — use the explicit history predicate above only when it covers the complete rule.
- Automatic validator/handler decision protection, enrollment inspection, token-to-conflict mapping, protected commit/rollback ownership, immediate-append refusal, validate-only guard completion and early HTTP owner completion — own the guarded append directly and inspect its result before responding, or delegate the whole intent to a service with protected completion.
- Configurable default concurrency strategy or first-append switch — use registered routing dimensions for dispatch-time checks, or pass the observed boundary/absence explicitly. Never substitute a stored view for protected evidence.
