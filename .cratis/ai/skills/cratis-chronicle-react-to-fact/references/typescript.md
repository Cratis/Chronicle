<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/typescript.md -->
# React to a fact in a Node server

## Contents

- Bind one handler
- Select input and control replay
- Define callbacks at runtime
- Produce a result from a per-event class method
- Process a page and recover
- Occurrences and effect receipts
- Not supported in this SDK

## Bind one handler

Use `@cratis/chronicle` on a long-lived Node client with keepalive enabled. Import the decorated event and reactor modules before artifact discovery. The owning store discovers and registers artifacts on connection and reconnection; don't call `register()` again to wait for readiness. Names here are illustrative; `carrier` is an application gateway that records a receipt atomically with issuing the notice.

```ts
import { eventType, handles, onceOnly, reactor, startAtTail,
    type EventContext, type ReactorDelivery, type ReactorServices } from '@cratis/chronicle';

@eventType()
class ParcelDispatched {}

@reactor('carrier-notices')
@startAtTail()
class CarrierNotices {
    @handles(ParcelDispatched)
    @onceOnly()
    async notify(_: ParcelDispatched, context: EventContext, services: ReactorServices, delivery: ReactorDelivery) {
        await carrier.notify(context.eventSourceId, `${delivery.id}:issue-notice`, services.signal);
    }
}
```

With a configured `ChronicleClient`, `const store = await client.getEventStore('shipping', 'operations')`; then `await store.reactors.waitTillSubscribed('carrier-notices')` before appending a live test event. Verify one notice, including after failure between gateway success and acknowledgement. `delivery.id` includes reactor, store, namespace, sequence, partition and sequence number. Don't use a fresh request ID on retry. Services also expose `eventStore` and `readModels`; for example `await services.readModels.findInstanceById(ParcelStatus, context.eventSourceId)` returns null if absent. Choose the key explicitly if it differs; stored state may lag.

Without an explicit ID the class name becomes the ID. Without `@handles`, the method name must match the event class name with only the first character lowercased. Type annotations alone do not bind a method. The event argument is parsed JSON typed as the class, not an instance: read fields only; methods, getters and `instanceof` do not work, and a date field arrives as its serialized string. Without an `artifactActivator` the SDK constructs the reactor with no arguments and reuses it on the observation. For scoped dependencies configure the client's `artifactActivator`, e.g. `type => ({ instance: container.resolve(type) })`; activation for event processing covers the page, not each entry.

## Select input and control replay

- The default sequence is `event-log`, with compatibility generation delivery. To pin a contract on another sequence use `@reactor('carrier-notices', sequenceId, EventGenerationDelivery.Pinned)`. External facts arrive in `inbox-<source store>` (e.g. `@reactor('carrier-notices', 'inbox-dispatch')`); this SDK does not provision forwarding, so register exactly one subscription with a stable ID for that source, and the producer must publish to its outbox (see `cratis-chronicle-publish-contract` where installed).
- Label the observer with `@tag('dispatch')` or `@tags('dispatch', 'operations')`. To restrict input, stack `@filterEventsByTag('urgent')` and `@filterEventsByTag('priority')` (either tag); add `@eventSourceType('Parcel')` and/or `@eventStreamType('Outbound')` for additional required matches. Labels alone never select input.
- Omit `@startAtTail()` for initial catch-up. Tail only skips existing history for a new checkpoint. Omit `@onceOnly()` when the normal method should run on replay; place it on the class instead to make the entire subscription non-replayable. Neither decorator prevents retry.
- On a replayable reactor use a separate `@replay(ParcelDispatched) async rebuild(event: ParcelDispatched) { await rebuildIndex(event); }` to replace the normal method during replay or handle that type only during replay. `@replay()` infers the type from `replayParcelDispatched`. Do not combine it with `@handles` on one method.
- For auxiliary state implement both `async beginReplay()` and `async endReplay()` (`ICanBeNotifiedWhenReplay`), or both `async beginReplayPartition(partition: string)` and `async endReplayPartition(partition: string)` (`ICanBeNotifiedWhenPartitionReplayed`). Keep durable progress outside the instance.

## Define callbacks at runtime

Use alternatives to class registration, not additional registrations of the same ID. Event types must already be known. For manual class discovery the operations are `await store.reactors.discover()` then `await store.reactors.register()`.

```ts
const r = store.reactors;
const definition = r.define('dispatch-index', b => b.on(ParcelDispatched,
    async (event, context) => { await indexParcel(event, context.eventSourceId); }));
await r.register(definition);
```

Alternatively `register(id, builderCallback)` defines and starts in one call. `b.subscribe((content, context) => audit(content, context))` binds all known types, after any matching typed callbacks. Chain `.onEventSequence(sequenceId)`, `.withEventGenerationDelivery(EventGenerationDelivery.Pinned)` or `.notReplayable()` only when needed. For untyped content and cancellation: `await r.register('dispatch-export', b => b.withEventType(ParcelDispatched), async ({ content, context }, signal) => { await exportParcel(content, context, signal); })`. Runtime callbacks complete work themselves and return void; `await r.unregister('dispatch-export')` stops the subscription.

## Produce a result from a per-event class method

Return a registered event instance (directly or via a promise) to append it to the event log. Bare results inherit the triggering source, stream type and stream ID; subject defaults to the triggering source. A declared reactor source type or stream type supplies the corresponding output type. For a different destination return an `EventForEventSourceId` object. Mix both forms in an ordered array for one `appendMany`:

```ts
return [new ParcelIndexed(), { eventSourceId: sortingHub, event: new HubNotified(),
    subject: context.eventSourceId, eventStreamId: shiftId, eventStreamType: 'Shift', eventSourceType: 'Hub' }];
```

Wrappers pass through rather than merging bare-event defaults. Return nothing for no append; unrecognized objects are ignored. Append failure fails processing. For an application contract configure `reactorResultHandler` in client options, e.g. `async (result, context) => { if (!(result instanceof IssueNotice)) return false; await issueNotice(result, context); return true; }`. It runs before event interpretation and claims the **whole** result; it can also receive reactor type, store and namespace. For command decisions use the integration in `cratis-arc-invoke-command` (where installed) rather than treating commands as facts. An Arc-owned connection (`withChronicle` with a connection string) executes returned Arc commands by itself. A client you construct yourself and pass to `withChronicle` does not: nothing fails, the returned commands are just never executed. Set `reactorResultHandler: reactorCommandResultHandler(() => app.server, '<event store>')` (from `@cratis/arc.chronicle`) in the options the client is created with, before it connects.

## Process a page and recover

```ts
@reactor('parcel-index')
@batchSize({ maxEvents: 100, maxBytes: 262144 })
class ParcelIndex {
    @observes(ParcelDispatched)
    async update(batch: EventBatch, page: BatchContext) {
        const stopped = new Set<string>();
        for (const entry of batch.ofType(ParcelDispatched)) {
            if (stopped.has(entry.context.eventSourceId)) continue;
            try { await indexParcel(entry.event, entry.context.eventSourceId); }
            catch (error) {
                if (isTemporary(error) && page.canDefer) batch.defer(entry.context, 2000);
                else batch.fail(entry.context, error);
                stopped.add(entry.context.eventSourceId);
            }
        }
    }
}
```

Stack `@observes` for more types on one method; never bind a type to two methods. Iterate the filtered `EventBatch` or inspect `events`, `length`, `partitions`, `ofType(Type)`. Return void. `BatchContext` describes the full page: `observerId`, `eventStore`, `namespace`, `eventSequenceId`, `origin` (live/catch-up/replay/retry), `isReplay`, `partitions`, `eventCount`, `firstSequenceNumber`, `lastSequenceNumber`, `deadline`, `signal`, `canDefer`. For partial progress record an outcome without throwing, skip later entries for that partition, and continue independent partitions. Pass a source ID instead of context to fail/defer from its first matching entry. Unsupported deferral becomes failure. Throwing fails participating partitions; expect duplicates on retry. Kernel bounds apply if unspecified; an oversized entry travels alone. `maxDelayMilliseconds` is a hint, not a live-page fill timer.

For readiness `waitTillSubscribed(id, { timeout: 10000, signal })` times out in milliseconds (default 5000); subscription does not prove catch-up. Inspect `await r.getStateFor(CarrierNotices)` and `await r.getFailedPartitionsFor(CarrierNotices)`. Fix the cause, then inspect the outcome of `await r.retryFailedPartition(CarrierNotices, partition)`. `await r.replay(CarrierNotices)` requests replay; these operations also accept an ID. Only to intentionally abandon work use `await store.observers.fastForward('carrier-notices')`, not retry.

These are authorized operator actions, never automatic recovery. Read each outcome; an accepted request finishes in the background, so re-read the state afterwards.

| Call | Result |
| --- | --- |
| `retryFailedPartition(...)` | `PartitionRetryOutcome`: `Started` or `Accepted` proceed; `PartitionNotFound` means nothing is failed for that key; `ObserverQuarantined` and `PartitionQuarantined` need the quarantine cleared by an operator first; `Unknown` is inconclusive |
| `replay(...)` | `{ started, jobId? }`; follow the job with `store.jobs.getJob(jobId)` |
| `store.observers.fastForward(id)` | `outcome` (`FastForwarded`, `AlreadyAtTail`, `Accepted`, or the refusals `Replaying` and `NotAvailable`; `Unknown` is inconclusive) with `previousNextEventSequenceNumber` and `nextEventSequenceNumber`. Skipped events are never delivered |
| `store.observers.remove(id)` | `isRemoved`, `outcome` (`Removed`, `ObserverNotFound`, or the refusals `ObserverActive` and `ObserverSubscribed`) and `blockingNamespace`. Removes an observer whose code is gone from **every** namespace of the store; read-model data stays. There is no override: stop the declaring application first |
| `store.jobs.stop(jobId)`, `resume(jobId)`, `delete(jobId)` | Pause, continue or remove a kernel job such as a replay; the ID is a `JobId`, `Guid` or GUID string. A refusal rejects the promise |

For best-effort view changes instead, `@readModelReactor(ParcelStatus, 'parcel-view-watch')` on a class with `async modified(model: ParcelStatus) { await refreshDisplay(model); }` watches modifications. Implement `added` and/or `removed` when needed; each accepts the model and optional second changeset argument. On removal the model may be empty; identify the instance by the changeset's `key`. Use a fact reactor for durable work.

- **Changeset:** `namespace`, `key`, `readModel`, `removed`, `changeType` (`ReadModelChangeType.Added`, `Modified` or `Removed`) and optional `changeContext` (`eventStore`, `namespace`, `sequenceNumber`, `correlationId`, `occurred`); the change context is not an `EventContext`.
- **Registration:** import the class before obtaining the store. The watched model must be a registered root read model with its own projection or reducer. The ID defaults to the class name. Keepalive is required.
- **Results:** return nothing, or `EventForEventSourceId` wrappers (appended as one batch to the event log of the changeset's namespace). A bare event fails that change before any append, because a read-model key is not necessarily an event source ID.
- **Delivery:** one serial consumer per class. There is no initial snapshot, checkpoint, replay or retry; changes during an outage are missed and a change can arrive twice. A failing change is logged, passed to `readModelReactorOnError` and skipped.
- **Shutdown:** `store.readModelReactors.stop()` or disposing the client stops dispatch; then `await store.readModelReactors.completion` to drain in-flight handlers. `completion` rejects when a watcher fails terminally, so supervise it in a long-running service.

Batch declaration mistakes fail registration; outcome mistakes fail the page:

| Error | Cause |
| --- | --- |
| `EventTypeObservedByMoreThanOneMethod` | One event type is bound to two methods of the class |
| `InvalidBatchMethod` | A batch method also carries `@handles`, `@replay` or `@onceOnly`, or observes an unregistered event class |
| `BatchMethodReturnedAValue` | A reactor batch method returned something; append explicitly instead |
| `PartitionNotInBatch` | `fail`/`defer` named a source the page holds no events for |
| `ReducerMixesBatchAndPerEventMethods` | A reducer declares both per-event methods and a batch method |

## Occurrences and effect receipts

Declare a trigger payload with `@trigger(id)` and its handler with `@occurrenceHandler(Trigger)`. Record ingress with `store.occurrences.record(triggerId, payload, idempotencyId)`; it throws `OccurrencesNotSupported` when the kernel lacks occurrences. In the handler, derive a key with `context.effectKey(name)` and store the receipt in the same unit of work with `unitOfWork.useEffectReceipt(key, response?)`; read it back with `store.occurrences.getEffectReceipt(key)`. The SDK has no effect epoch. A commit that throws `EffectReceiptMissing` (a subtype of `EffectReceiptNotValid`) may already have written: read the receipt back before retrying.

## Not supported in this SDK

- A reactor, reducer or projection that handles another store's events reads that store's inbox. Declare the store with `@eventStore('name')` on the reactor or on its event types; the store is inferred from the event types when they declare one. It cannot be combined with an explicit event sequence (`EventStoreCannotBeCombinedWithExplicitEventSequence`), and event types from several stores are refused (`MultipleEventStoresDefined`).
- Class-wide output stream ID or event metadata-provider interfaces: explicitly select the receiving sequence and return routed wrappers.
- Injected read-model arguments/key resolvers, reactor invocation middleware or per-event activation switch: use services, an explicit lookup and an application wrapper; keep per-event state local.
- Guarded ordered reactor returns and effect epochs: use an owning decision service for concurrency, or a durable application work queue with atomic receipts; never assume an automatic cross-system transaction.
- Reactor partition concurrency knob (`batchSize.maxConcurrency` is not one): bound downstream work within your handler. No reactor quarantine-clear or wait-for-position helper: inspect observer state and use the operator recovery path.
- Materialized change-window declaration on a read-model reactor: use explicit snapshot comparison if needed, or observe the underlying facts.
