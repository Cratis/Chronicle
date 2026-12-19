<!-- cratis-ai-managed: skills/cratis-chronicle-reduce-state/references/typescript.md -->
# Fold state in a Node server

## Contents

- Register a separate reducer
- Configure the definition
- Fold a batch instead
- Lifecycle and operations
- Not supported in this SDK

## Register a separate reducer

Use the project's single decorator mode. Standard decorators are the default: leave `experimentalDecorators` and `emitDecoratorMetadata` unset. In standard mode every serialized member of an event or read model is a public instance field, not an accessor, whose type the client can resolve: prefer an explicit `@field(Type)` from `@cratis/fundamentals`, which works in both modes; a default value the client can infer the type from also works. Constructor parameter properties (`constructor(readonly reservation: string)`) on events and read models require legacy mode. A project in legacy mode enables `experimentalDecorators`; also enable `emitDecoratorMetadata` when member types are to be inferred from emitted metadata. Explicit `@field(Type)` members do not depend on it.

Import `reflect-metadata` before decorated modules and load those modules before obtaining the event store. Use a long-lived client with keep-alive enabled. Names below are illustrative.

```ts
import 'reflect-metadata';
import { ChronicleClient, ChronicleOptions, eventType, handles, reducer, type EventContext } from '@cratis/chronicle';
import { field } from '@cratis/fundamentals';

@eventType('slot-reserved')
class SlotReserved {
    @field(String) reservation: string;
    constructor(reservation: string) { this.reservation = reservation; }
}

@eventType('reservation-ended')
class ReservationEnded {
    @field(String) reservation: string;
    constructor(reservation: string) { this.reservation = reservation; }
}

class Occupancy {
    @field(String) id = '';
    @field(String) reservation = '';
}

@reducer('slot-occupancy', undefined, Occupancy)
class SlotOccupancy {
    slotReserved(event: SlotReserved, current: Occupancy | undefined, ctx: EventContext): Occupancy {
        return current ?? { id: ctx.eventSourceId, reservation: event.reservation };
    }

    @handles(ReservationEnded)
    release(event: ReservationEnded, current?: Occupancy): Occupancy | undefined {
        return current?.reservation === event.reservation ? undefined : current;
    }
}

const client = new ChronicleClient(ChronicleOptions.fromConnectionString(process.env.CHRONICLE_CONNECTION_STRING!));
const store = await client.getEventStore('Scheduling');
const occupied = await store.readModels.findInstanceById(Occupancy, 'slot-42'); // null if absent
```

A handler is a prototype method (not an arrow field), named after the event in lower camel case or explicitly bound with `@handles`. Synchronous and promised results work. On event and read-model classes (not the reducer), name each constructor parameter after the field it assigns and keep the constructor safe to call without arguments: the client constructs these types with no arguments and then assigns fields. Treat the payload and state as data, not class instances. The optional third parameter supplies `sequenceNumber` (bigint), `occurred`, `causedBy` and other recorded metadata. Return the whole replacement, the current value to ignore, or `undefined` to remove. Never return `null`: it does not remove the model. Returning `null` passes it as current state to the next handler for the same event source in that delivery. If `null` is still the final result, a live reducer fails that event source instead of deleting the model, and `ReadModelScenario` keeps the null state; normal live delivery then skips the failed source until it recovers. When `undefined` is the final result of a successful delivery, the stored model is removed and a later reservation for the same source can recreate it. Throw on an unexpected failure.

The decorator registers both classes for discovery. Without a bound model constructor the identifier falls back to the reducer class name and the SDK registers an open schema. For explicit wiring supply `clientArtifactsProvider` in the options factory with `eventTypes: [SlotReserved, ReservationEnded]`, `reducers: [SlotOccupancy]`, `readModels: [Occupancy]` and the provider's remaining artifact lists; use `discoveryPatterns: []` to avoid scanning. Normal store startup handles discovery and registration (`store.reducers.discover()` and `register()` for explicit lifecycle management).

## Configure the definition

- ID and sequence: `@reducer('slot-occupancy', 'allocation-log', Occupancy)` subscribes to a named sequence. Omit the ID for the class name, the sequence for the event log. Do not use model-bound projection sequence decorators here.
- Active: `@reducer('slot-occupancy', undefined, Occupancy, false)` registers an inactive observer rather than maintaining it continuously. This is **not** a passive model declaration.
- Generations: `@reducer('slot-occupancy', undefined, Occupancy, undefined, EventGenerationDelivery.Pinned)` requests subscribed generations instead of the default compatibility delivery.
- Labels: `@tag('operations', 'slots')` (or `@tags`) on the reducer describes it; this does not select events.
- Filters: stack `@filterEventsByTag('indoor')` and `@filterEventsByTag('outdoor')` to admit either event tag. Add `@eventSourceType('slot')` and/or `@eventStreamType('schedule')` to intersect those requirements with the tag match. All these decorators are available from `@cratis/chronicle`.

## Fold a batch instead

Use **one** batch method instead of all per-event methods; stack `@observes` for the registered event classes. For example, this replaces the two handlers above (import `EventBatch`, `BatchContext`, `observes` and `batchSize` from `@cratis/chronicle`):

```ts
@reducer('slot-occupancy', undefined, Occupancy)
@batchSize({ maxEvents: 250, maxBytes: 262144, maxDelayMilliseconds: 20, maxConcurrency: 4 })
class SlotOccupancy {
    @observes(SlotReserved)
    @observes(ReservationEnded)
    reduce(batch: EventBatch, current: Occupancy | undefined, page: BatchContext) {
        for (const entry of batch) {
            if (entry.is(SlotReserved)) {
                if (!entry.event.reservation) {
                    batch.fail(entry.context, new Error('Missing reservation'));
                    return;
                }
                current ??= { id: entry.context.eventSourceId, reservation: entry.event.reservation };
            } else if (entry.is(ReservationEnded) && current?.reservation === entry.event.reservation) {
                current = undefined;
            }
        }
        return current;
    }
}
```

`batch.events` is ordered for one source; `ofType(SlotReserved)` narrows entries if order across types is immaterial. `page.partitions`, `eventCount`, `origin`, `isReplay`, `firstSequenceNumber`, `lastSequenceNumber`, `deadline` and `signal` describe the whole delivery. For a transient failure, if `page.canDefer`, call `batch.defer(entry.context, 750)` and return; otherwise fail. Both operations also accept a partition string. The first reported outcome wins and no tentative state is published. Unsupported deferral becomes failure.

Page limits apply to per-event delivery too. Event and byte bounds are positive integers; delay is a nonnegative integer in milliseconds and is only a hint: it is accepted but not currently enforced, so a live page holds what is already waiting; do not rely on it for latency or throughput. Omitted limits send zero, leaving sizing to the kernel. Partition concurrency defaults to Node's available parallelism, not parallel execution within a source.

## Lifecycle and operations

- For replay instrumentation implement paired instance methods `beginReplay()` / `endReplay()` and/or `beginReplayPartition(partition: string)` / `endReplayPartition(partition: string)`. Hooks may be async. Do not rely on fields populated by hooks to compute state.
- Default activation constructs one parameterless instance per observation stream. For scoped dependencies pass `artifactActivator` to the options factory, e.g. `artifactActivator: (type, ctx) => { const scope = scopes.open(ctx); return { instance: scope.resolve(type), dispose: () => scope.close() }; }` (`scopes` is application DI). Optional `run` wraps invocation; `complete` handles successful completion. Replay notifications can have their own activation.
- `await store.reducers.getStateFor(SlotOccupancy)` reports subscription, running state, last handled/next sequence number and tail. Poll with a deadline for freshness and check `await store.reducers.getFailedPartitionsFor(SlotOccupancy)` for stalled sources.
- `await store.reducers.retryFailedPartition(SlotOccupancy, 'slot-42')` requests targeted recovery after a fix. Inspect the returned outcome. `await store.reducers.replay(SlotOccupancy)` requests a rebuild; inspect `started` and the returned `jobId`, not just completion of the call. Reducer operations also accept the ID string or `ReducerId`.
- Only to discard pending work: `await store.observers.fastForward('slot-occupancy')`; inspect the outcome. This does not recalculate state.
- `await store.readModels.getInstances(Occupancy, 100n)` passes an event-count bound on the **all-instances** request (unlimited if omitted); not a historical lookup for one key.

## Not supported in this SDK

- Model-owned reducer transitions: use a separate decorated reducer and bind the output constructor.
- Reducer-specific foreign-store routing: subscribe through the owning store's configured inbox and select its sequence; the sequence argument alone does not create a subscription.
- Passive reducer model declaration and count-bounded reconstruction by key: reducer model registration remains active even when the observer is inactive. Use active keyed reads; for historical decisions fold an explicit history rather than treating a stored value as an as-of result.
- Explicit reducer version/hash and automatic semantic-change detection: plan a replay when changing transitions.
- Dedicated reducer middleware or wait-until-caught-up method: use artifact activation and bounded status polling respectively.
