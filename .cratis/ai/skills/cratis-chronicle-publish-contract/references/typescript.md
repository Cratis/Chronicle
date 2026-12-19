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

`@eventType` defaults to the class name, first generation and non-tombstone. Match the producer's ID, generation and field schema; the decorator does not set public visibility. Keep the subscription ID stable: register it at startup, including after a filter change. For several types chain `withEventType`. For an ID-only filter use `b.withEventType(new EventTypeId('ParcelCleared'))`: a known ID resolves through the client's catalog, an unregistered ID uses the first generation and non-tombstone; delivery still needs the type registered in `tracking`. An empty configuration selects the client's known types at registration, not just this contract. Neither form pins delivery.

## Publish and verify

Normally the visibility-owning producer publishes. If appending from Node to an **already verified public** registration, use the producer's store handle `dispatch` (not the consumer's client artifacts):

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

## Other outward integrations

To have the kernel deliver events to an HTTP receiver (webhook) or to register an external service it may call, read [webhooks and external services](typescript-integrations.md).

## Not supported in this SDK

- Public/private visibility or shared contract origin declarations: use a producer that owns and declares eligibility. An unspecified registration is not a substitute.
- Keyed append-once on the outbox: reconcile uncertain publication before retrying or use a publisher supporting keyed appends; identical payloads are not deduplicated.
- Event-target projection/reducer publication and its output sequence override: use a publisher supporting event targets for state-change semantics, or explicitly append when each occurrence should publish.
- Origin-inferred subscriptions, observer source-store override and discoverable subscription definitions: register `feeds.subscribe` explicitly and name the inbox on the observer. Selecting an input sequence alone creates no route.
- Subscription named-tag/audience filters and pinned generation delivery: provision these routes with a supporting client; do not overwrite them with a Node definition. For ordinary feeds select types explicitly and use compatible schemas. A reactor's generation delivery option is not an inbox delivery pin.
