<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/typescript.md -->
# Deliver a public contract to a Node consumer

Use `@cratis/chronicle` in the Node service and `@cratis/fundamentals` for schema fields. Names are illustrative. Have the producer register `ParcelCleared` as public in `dispatch`; in `tracking`, load the matching contract and inbox reactor **before** obtaining the store so they participate in artifact registration. Use the same namespace at both ends.

```typescript
import { ChronicleClient, ChronicleOptions, EventSequenceId, EventSequenceNumber,
    EventTypeId, eventType, handles, reactor } from '@cratis/chronicle';
import { field } from '@cratis/fundamentals';

@eventType('ParcelCleared')
class ParcelCleared {
    @field(String) readonly depot: string;
    constructor(depot: string) { this.depot = depot; }
}

@reactor('tracking-clearances', 'inbox-dispatch')
class TrackingClearances {
    @handles(ParcelCleared)
    async cleared(event: ParcelCleared): Promise<void> {
        console.info('Cleared at', event.depot); // replace with a repeat-safe effect
    }
}

const client = new ChronicleClient(ChronicleOptions.development()); // local kernel
const tracking = await client.getEventStore('tracking', 'trial');
const feeds = tracking.subscriptions;
await feeds.subscribe('clearances', 'dispatch', b => b.withEventType(ParcelCleared));
```

`@eventType` defaults to the class name, first generation and non-tombstone. Match the producer's ID, generation and field schema; `@eventType` alone registers the type as private. Keep the subscription ID stable: register it at startup, including after a filter change. For several types chain `withEventType`. For an ID-only filter use `b.withEventType(new EventTypeId('ParcelCleared'))`: a known ID resolves through the client's catalog, an unregistered ID uses the first generation and non-tombstone; delivery still needs the type registered in `tracking`. Always name the types: an empty configuration selects every type the client knows at registration, not just this contract. When it knows none, the client logs a warning and still registers the subscription, which then receives nothing or keeps the types it had before. Neither form pins delivery.

`subscribe` succeeds even before the subscription listens. Before publishing events it must receive, require `await feeds.waitUntilReady?.('clearances', 10_000)` to be `EventStoreSubscriptionReadiness.Ready` (exported from `@cratis/chronicle`). `NotReady` means the wait ran out; `Unknown` comes from an older kernel and does not mean ready.

## Publish and verify

The producer marks the contract public: `@publicEvent` on the event type, or `@eventStore('<store>')`, which also makes it public. Appending a private type to the outbox does not throw: `append` returns a failed result whose error is `PrivateEventTypeCannotBeAppendedToOutbox`. When appending from Node to a public registration, use the producer's store handle `dispatch` (not the consumer's client artifacts):

```typescript
const outbox = dispatch.getEventSequence(new EventSequenceId('outbox'));
const result = await outbox.append('parcel-42', new ParcelCleared('north'));
if (!result.isSuccess) throw new Error('Publication rejected');
```

Use `appendMany('parcel-42', events)` for a batch and inspect each result. Do not mix private and public events in the batch. To supply routing metadata for a separately provisioned filter, pass `{ namedTags: [new NamedTag('audience', 'tracking')] }` as append options (`NamedTag` from `@cratis/chronicle`); that does not configure the subscription.

In a disposable namespace with a fresh parcel key, poll the **unfiltered-by-type** inbox for that key so an unexpected private event is not hidden:

```typescript
const inbox = tracking.getEventSequence(new EventSequenceId('inbox-dispatch'));
const until = Date.now() + 10_000;
for (;;) {
    const rows = await inbox.getFromSequenceNumber(EventSequenceNumber.first, 'parcel-42');
    if (rows.some(r => r.eventType.id.value !== 'ParcelCleared')) throw new Error('Unexpected type');
    if (rows.some(r => r.content.depot === 'north')) break;
    if (Date.now() >= until) throw new Error('Clearance not delivered');
    await new Promise(resolve => setTimeout(resolve, 100));
}
```

Verify the reactor effect independently. If no row arrived, inspect the source outbox and matching namespace, then `await feeds.getAll()` on the destination: entries expose `id.value`, `sourceEventStore` and `eventTypes`, not forwarding progress. Inspect the forwarding observer for a stalled partition, a type `tracking` has not registered, or an incompatible schema. To reprocess delivered rows, use `await tracking.reactors.replay(TrackingClearances)`; do not replay forwarding merely to rerun the handler. To retire the route use `await feeds.unsubscribe('clearances')`; existing rows remain.

## Named-tag and audience filters

Pass named tags as the fourth argument of `feeds.subscribe` to receive only matching events; values under the same name are alternatives:

```typescript
await feeds.subscribe('clearances', 'dispatch', b => b.withEventType(ParcelCleared),
    [new NamedTag('audience', 'tracking')]);
```

Alternatively set `audiences` in `ChronicleOptions` (source store name to audience values) so implicit subscriptions use an exact-matching audience filter. A filter is routing, not authorization.

## Other outward integrations

To have the kernel deliver events to an HTTP receiver (webhook) or to register an external service it may call, read [webhooks and external services](typescript-integrations.md).

## Keyed publication and automatic inbox routing

`appendOnce(eventSourceId, event, idempotencyKey)` and `appendManyOnce` on an event sequence make a retried publication idempotent. An identical retry returns the original sequence number with `wasAlreadyAppended: true` and writes nothing. They throw `IdempotentAppendsNotSupported` without sending when the connected kernel does not advertise `idempotent-appends`; they never fall back to an unkeyed append. Always check `hasIdempotencyConflicts` and `idempotencyConflicts` (`reason`: `content`, `generation` or `unverifiable`); do not rely on `isSuccess` alone. A repeated key for the same event type in another generation is refused without writing, so use a new key for a different operation.

Reactors, reducers and projections that observe events of another store (`@eventStore('<store>')` on the observer or on its event types) are routed to that store's inbox and the client registers the subscription named after the source store when the artifacts register. The automatic subscription only widens (an existing audience-only filter that exactly matches `audiences` still gets the added event types): it refuses with `ImplicitSubscriptionCannotBeVerified` when this client may not read the target store's subscriptions, `ImplicitSubscriptionIdentifierInUse` when a subscription with that identifier reads another source store, `ImplicitSubscriptionIsConstrained` where an existing subscription uses named tags, source namespaces or pinned generation delivery, and `ImplicitSubscriptionWouldBeNarrowed` when `audiences` would narrow an existing subscription. All four are exported from `@cratis/chronicle`, so match them with `instanceof`.

## Publish from a projection or reducer

Make the projection or reducer target an event type and decorate that type with `@publishTo(<sequence>)` to select the output sequence, not the sequence it reads. The outbox needs a public type; the event log is rejected. Without `@publishTo` the TypeScript client keeps the configured read-model sink, unlike .NET, which defaults to the outbox. Keep an explicit `feeds.subscribe` for other filters and for an observer that names its inbox sequence; an explicit sequence cannot be combined with `@eventStore`.

## Not supported in this SDK

- Pinned generation delivery: provision this route with a supporting client; do not overwrite it with a Node definition. For ordinary feeds select types explicitly and use compatible schemas. A reactor's generation delivery option is not an inbox delivery pin.
