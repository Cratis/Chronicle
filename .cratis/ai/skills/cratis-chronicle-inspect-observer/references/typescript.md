<!-- cratis-ai-managed: skills/cratis-chronicle-inspect-observer/references/typescript.md -->
# Inspect an observer from the Node service

Use the service's configured `@cratis/chronicle` client with read access to the affected store and namespace. Names are illustrative. Start with the accepted write's actual position (`acceptedPosition: bigint`), sequence ID (`sequenceId: string`), expected observer ID and expected partition key; the key need not be the source ID.

```ts
import { EventSequenceNumber } from '@cratis/chronicle';

const store = await client.getEventStore(storeName, namespace);
const row = (await store.observers.getAll()).find(o =>
    o.id === observerId && o.eventSequenceId.value === sequenceId);
if (!row) throw new Error('Check observer registration and sequence');

// The top three unsigned 64-bit values are reserved. Zero is an actual position.
const actual = (n: EventSequenceNumber) => n.value < EventSequenceNumber.beforeFirst.value;
const last = row.lastHandledEventSequenceNumber;
const next = row.nextEventSequenceNumber;
const progress = {
    type: row.type, state: row.runningState, count: row.handledEventCount.toString(),
    last: actual(last) ? last.toString() : undefined,
    next: actual(next) ? next.toString() : undefined,
    behind: actual(last) ? last.value < acceptedPosition : undefined
};

const records = await store.failedPartitions.getFailedPartitionsFor(row.id);
const history = records.filter(f => f.partition === expectedPartition).map(f => ({
    id: f.id, observer: f.observerId, partition: f.partition,
    attempts: f.attempts.map(a => ({
        time: a.occurred, position: actual(a.sequenceNumber) ? a.sequenceNumber.toString() : undefined
    }))
}));
```

`next` is expected, not completed; `count` counts events, not positions. `Active` alone doesn't prove delivery; `Suspended`, `Replaying`, `Disconnected`, `Quarantined` and `Unknown` describe the observer, not this partition. Even when `behind` is false, verify the persisted result or external effect. Keep positions as bigint for comparison and strings for JSON. The SDK maps omitted numeric progress fields to zero; corroborate unexpected zeroes rather than assuming delivery.

Failures are queried by observer ID, not sequence. Each attempt has an `occurred` Date, a `sequenceNumber`, `messages` and `stackTrace`; keep the last two private. Missing attempts/messages map to empty arrays and missing stack to an empty string. An empty history is not success; don't turn a rejected read into `[]`. For a namespace-wide incident use `await store.failedPartitions.getAllFailedPartitions()` instead.

## Subscription and tail

For a known reactor use its decorated class when available. Check the returned sequence before interpreting state:

```ts
const state = await store.reactors.getStateFor(DispatchNotifier);
if (state.eventSequenceId.value !== sequenceId) throw new Error('Wrong sequence');
const subscribed = state.isSubscribed;
const tail = state.tailEventSequenceNumber;
```

State also returns `id`, `runningState`, `lastHandledEventSequenceNumber` and `nextEventSequenceNumber`. An unknown observer on the queried sequence can report not subscribed. A list row has no subscription flag. For a reducer use `await store.reducers.getStateFor(ShipmentTotals)`. Both facades accept their typed ID, a string ID or a decorated constructor; ID lookup falls back to the event log if the target isn't known locally. Both also offer `getFailedPartitionsFor` with the same arguments.

For a projection, the read model is the handle: `await store.projections.getStateForModel(ShipmentOverview)`, or `getStateFor(projectionId)` with a typed or string ID. Projection state has `runningState`, `isSubscribed`, `lastHandledEventSequenceNumber`, `nextEventSequenceNumber` and `tailEventSequenceNumber`, but no `id` or `eventSequenceId` to check; the sequence is taken from the local definition, or the event log for an ID this process doesn't know, so confirm the sequence on the list row. Read its failures with `await store.projections.getFailedPartitionsForModel(ShipmentOverview)`, and resolve its observer ID for the list row with `store.projections.getProjectionIdFor(ShipmentOverview)`. The model lookups throw when no projection for that read model is known locally; a declarative projection must declare its read model explicitly to be resolvable.

For webhook **definitions**, `await store.webhooks.getWebhooks()` lists the store's definitions, not live namespace subscriptions. Match `Identifier` and `EventSequenceId`; inspect `EventTypes`, `IsActive` and `IsReplayable`. Replay policy is not replay status; don't export `Target`.

On the affected sequence, `await sequence.getTailSequenceNumberForObserver(DispatchNotifier)` asks for the tail filtered by event types inferred from discovered event classes and convention-named prototype handlers. This is not a query for the server's installed subscriptions or a checkpoint.

## Correlate jobs

```ts
const jobs = await store.jobs.getJobs(); // namespace-wide discovery
// With a correlated job ID (GUID string, Guid or JobId):
const job = await store.jobs.getJob(jobId);
if (job) {
    const steps = await store.jobs.getJobSteps(jobId);
    // Inspect the job and its steps; do not change them.
}
```

`getJob` returns `undefined` for no match, not a completed status. A recommendation alone does not identify a running job.

## Append-completion wait

For projections, `store.projections.waitTillCaughtUp([Model])` returns `isCaughtUp`, `timedOut`, `failedPartitions` and `outstandingProjections` (default timeout 5000 ms; an older kernel throws `KernelDoesNotSupportCaughtUpWait`). Otherwise the `AppendResult` of the original write can wait, through `result.waitForCompletion(...)`; its timeout and cancellation options are taught in `cratis-chronicle-record-event`. Check the append's own `isSuccess` first: a rejected append resolves the wait as successful with no failed partitions. The result carries only `isSuccess` and `failedPartitions`, with no outstanding-observer list or timed-out flag; a timeout or abort rejects the promise instead, which is inconclusive. The wait is keyed by position alone, so it covers every observer on the sequence: any whose last handled position is below the write keeps it outstanding, even if it doesn't consume this event type. Match failed partitions by observer ID and partition as above.

## Not supported in this SDK

- Single-observer subscription lookup on `store.observers` itself: use the reactor, reducer or projection state facade; otherwise inspect the observer in Workbench.
- Observer owner, installed event types/generations, replayability and running-state transition time on inspection records: check the deployed definition and scoped operator diagnostics; don't infer policy or timing from `runningState`.
- Failure resolution, partition quarantine flags and attempt kind on failure records: use scoped operator diagnostics, or report unknown. Don't infer an unresolved failure from history, classify raw message text, or supply a made-up kind to the local summary script.

## Recover a failed partition

After repair and authorization, use the decorated reactor class and the partition from `getFailedPartitionsFor`. Use a bare ID only for a locally known registration on the intended sequence: an unknown ID falls back to the event log. If neither is available, use the CLI or Workbench.

```ts
import type { IEventStore } from '@cratis/chronicle';
import type { Constructor } from '@cratis/fundamentals';

export async function retry(store: IEventStore, reactor: Constructor, partition: string) {
    return await store.reactors.retryFailedPartition(reactor, partition);
}
```

`PartitionRetryOutcome.Started` and `.Accepted` are not completion. `PartitionNotFound` means no matching failure; `ObserverQuarantined` and `PartitionQuarantined` require operator attention to the indicated fence; `Unknown` is inconclusive. Re-read `await store.reactors.getFailedPartitionsFor(reactor)`. Reducers also expose `retryFailedPartition`.

**Common mistakes:** Don't substitute fast-forward for retry. Don't discard a replay job ID: `await store.reactors.replay(id)` returns `{ started, jobId? }`, while `await store.projections.replayForModel(Model)` returns a `JobId`; follow an actual ID with `await store.jobs.getJob(jobId)`.
