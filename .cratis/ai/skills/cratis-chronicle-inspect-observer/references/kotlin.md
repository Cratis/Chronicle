<!-- cratis-ai-managed: skills/cratis-chronicle-inspect-observer/references/kotlin.md -->
# Inspect an observer from Kotlin

Use the application's configured Chronicle client in a suspending function. Select the store and namespace from the append evidence: `val store = client.getEventStore(storeName, namespace)`. Pass that `IEventStore` to the inspection; do not start a second subscriber or register anything. Names below are illustrative.

## Find progress and the matching failure history

```kotlin
import io.cratis.chronicle.IEventStore
import io.cratis.chronicle.eventSequences.EventSequenceId
import io.cratis.chronicle.eventSequences.EventSequenceNumber

private fun EventSequenceNumber.actual(): Long? =
    value.takeIf { isActualValue && this != EventSequenceNumber.unset && it >= 0 }

suspend fun inspect(
    store: IEventStore, sequenceId: EventSequenceId, observerId: String,
    partition: String, accepted: EventSequenceNumber
) {
    val row = store.observers.getAll().singleOrNull {
        it.id == observerId && it.eventSequenceId == sequenceId
    }
    if (row == null) {
        println("No unique matching registration; check scope and observer ID")
        return
    }
    val handled = row.lastHandledEventSequenceNumber.actual()
    val target = accepted.actual()
    val behind = if (handled != null && target != null) handled < target else null
    println("${row.id} ${row.eventSequenceId} ${row.type} ${row.runningState}")
    println("last=$handled next=${row.nextEventSequenceNumber.actual()} behind=$behind count=${row.handledEventCount}")

    val records = store.failedPartitions.getFor(row.id).filter { it.partition == partition }
    for (record in records) {
        for (attempt in record.attempts) {
            println("${record.id} ${attempt.occurred} position=${attempt.sequenceNumber.actual()}")
        }
    }
}
```

`type` distinguishes Reactor, Projection, Reducer, External and Unknown. `runningState` distinguishes Active, Suspended, Replaying, Disconnected, Quarantined and Unknown. Neither next position nor handled count proves delivery. Zero is a real position; `isActualValue` alone does not exclude `unset`.

`getFor(DispatchReactor::class)` resolves the declared observer ID when the local class is known. Both overloads query by observer ID, not sequence ID. Each record has `id`, `observerId`, `partition` and `attempts`; `record.lastAttempt` is null for empty history. Attempt `messages` and `stackTrace` are for private diagnosis, not reports. An absent or unparseable attempt timestamp maps to the epoch. No matching record is not proof of delivery; let lookup errors propagate rather than treating them as empty results.

For webhook **definitions**, `store.webhooks.getAll()` lists the store's definitions, not live namespace subscriptions. Match `identifier`; inspect `isActive` and `isReplayable`. Replay policy is not replay status; don't export `target`.

## Check the tail or a job when needed

```kotlin
val sequence = store.getEventSequence(sequenceId)
val tail = sequence.getTailSequenceNumber()                      // whole sequence
val sourceTail = sequence.getTailSequenceNumber(eventSourceId)   // one source
val relevantTail = sequence.getTailSequenceNumberForObserver(DispatchReactor::class)
```

The class-based tail filters by handled event types, not live subscription status. Compare actual positions only; a tail is not a checkpoint.

```kotlin
val jobs = store.jobs.getJobs()                 // scoped snapshot
val job = store.jobs.getJob(jobId)              // UUID string, null if absent
if (job != null) {
    val steps = store.jobs.getJobSteps(jobId)   // inspect work within this job
}
```

Job and step reads return summary responses. A recommendation is not a job; absence is not completion.

## Operator changes (not inspection)

These change kernel state. Run one only after the operator has chosen it from the evidence above.

| Call | Effect |
| --- | --- |
| `store.jobs.stop(jobId)` / `resume(jobId)` / `delete(jobId)` | Stop, resume or delete one job in this store and namespace; the ID is a UUID string, anything else throws `IllegalArgumentException` |
| `store.observers.remove(observerId)` | Remove an event-log observer whose declaring code is gone, for the whole store. Read model data and sink containers stay |

`remove` returns an `ObserverRemovalResult`; act on `isRemoved` or `outcome`, never assume success:

| `outcome` | Meaning |
| --- | --- |
| `Removed` | The observer and everything keyed to it is gone |
| `ObserverNotFound` | No observer with that ID in the store |
| `ObserverActive` | Still running in a namespace (`blockingNamespace`); stop the declaring application first |
| `ObserverSubscribed` | A client is still subscribed in `blockingNamespace`; its declaring code is still deployed |

## Not supported in this SDK

- Single-observer live subscription lookup, owner, subscribed type/generation list, state-change timestamp and replayability on observer rows — inspect the deployment and scoped Workbench diagnostics; do not infer these from a list row.
- Namespace-wide failed-partition listing — inspect Failed partitions in Workbench or query each relevant registered ID.
- Resolution and partition-quarantine flags, and structured attempt kind — consult operator diagnostics; report unavailable fields as unknown. Observer quarantine is not a partition status, and message text is not a reliable classifier.
- Append-completion wait — compare the observer's last handled position with the accepted position and read its failed partitions as above; never append again to obtain a result.

## Recover a failed partition

After repair and authorization, `store.failedPartitions.retry(observerClass, partition)` targets the sequence declared by the reactor or reducer class. The ID overload defaults to the event log; pass the declared `EventSequenceId` for another sequence. Both return `Unit`, not a retry outcome. Re-read `store.failedPartitions.getFor(observerClass)` and check progress for the same partition.

**Common mistakes:** Don't infer acceptance or delivery from normal return. These client services expose neither replay initiation nor quarantine clearance; use authorized CLI or Workbench operations, not `fastForward`, which skips pending work.
