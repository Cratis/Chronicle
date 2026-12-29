<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/typescript.md -->
# Record events with the TypeScript client

## Contents

- Declare
- Append
- Declared event source
- Unit of work
- Schedule a later fact
- Wait for observers
- Change history
- Read back
- Seed
- Keyed appends, revisions and bounded reads
- Not supported in this SDK

Names are illustrative. Import from `@cratis/chronicle`; `@field` comes from `@cratis/fundamentals`. The client runs on Node, not in a browser. Event classes must be loaded during artifact discovery before the first append.

```ts
const client = new ChronicleClient(ChronicleOptions.fromConnectionString(connectionString));
const store = await client.getEventStore('Orders', tenantNamespace);
const log = store.eventLog; // use store.getEventSequence(id) only for another intended sequence
```

Reuse the client; `client.dispose()` at shutdown. Use actual event class instances, not structurally similar object literals.

## Declare

```ts
@eventType()                       // ID = constructor.name, generation 1
class OrderPlaced {
    @field(String) customerName!: string;
    @field(Number) total!: number;
}

@eventType('order-placed')         // pinned ID: required if the build renames classes
class OrderSubmitted { @field(Number) total!: number; }

@eventType('order-priced', 2)      // generation; only together with a migration
class OrderPriced { @field(Number) net!: number; }

@eventType(true)   // tombstone
class OrderRemoved {}

@eventType() @tags('sales', 'audit')   // static tags; @tag('sales') for one
class OrderDiscounted { @field(Number) amount!: number; }

@eventType() @compensationFor(OrderDiscounted)
class OrderDiscountWithdrawn { @field(String) reason!: string; }
```

Schema rules (they also apply to read models):

- Use one decorator mode per project. With standard decorators, declare every serialized member as a public instance field with `@field(Type)` or a default value the type can be inferred from; getters and constructor parameter properties are not serialized. Legacy decorators (`experimentalDecorators` with `emitDecoratorMetadata`) also infer types and accept parameter properties.
- Arrays need the element type: `@field(Array, { genericArguments: [OrderLine] })`. A concept class declares `static readonly valueType = Number` (or `String`, `Boolean`, `Guid`, `Date`).
- An event property stores only the fields of its declared class. Assign a subclass instance and the subclass's own fields are lost, while the append still succeeds; the client at most logs a warning, once per event type and property path. Declare the subclass itself: `@field(CardPayment)`, or `genericArguments: [CardPayment]` for a list.
- The class must be constructible without arguments: no validation, freezing or side effects in the constructor. Name constructor parameters after the fields they assign.
- An unresolvable member type rejects `getEventStore(...)` with one `AggregateError` listing every such type, before anything is registered.

Supply the route on the write; do not rely on class metadata to route a direct append. `@subject()` on a property names the person; it is resolved at append, with the option `subject` taking precedence and the source ID as the fallback.

## Append

```ts
const result = await store.eventLog.append(orderId, Object.assign(new OrderPlaced(), { customerName, total }));
if (!result.isSuccess) {
    // result.constraintViolations, result.concurrencyViolation, result.errors
    return;
}
const position = result.sequenceNumber;
```

A fulfilled promise is not acceptance; always check `isSuccess`. `AppendOptions` fields: `correlationId`, `sourceType`, `streamType`, `streamId`, `subject`, `occurred`, `concurrencyScope`, `tags`, `namedTags`, `concurrencyScopes`, `eventSource`, `eventStream`.

```ts
await store.eventLog.append(orderId, shipped, { streamType: 'Fulfilment', streamId: shipmentId, tags: ['priority'] });

// Several facts, one source, atomic
await store.eventLog.appendMany(orderId, [placed, discounted]);

// Mixed sources, atomic
await store.eventLog.appendMany([
    { eventSourceId: orderId, event: placed },
    { eventSourceId: customerId, event: customerOrdered, eventStreamType: 'Orders' }
]);

// Named tags
await store.eventLog.append(orderId, placed, { namedTags: [new NamedTag('channel', 'web')] });
```

Check every result in the `AppendResult[]` returned by either batch overload. Plain tags combine type, entry and shared tags; named tags merge exact pairs (entry first). Supply `occurred: historicalDate` only to override kernel time. The source ID argument, not `options.eventSourceId`, selects the instance. A transport exception may leave acceptance unknown.

For a decision based on an earlier read, pass `concurrencyScope: { sequenceNumber: observedTail.value, eventSourceId: true }`, or `concurrencyScopes: { [orderId]: scope }` for a batch. Match the read predicate (source ID flag, `eventSourceType`, `eventStreamType`, `eventStreamId`, `eventTypes`); on conflict read and decide again. A plain append uses `ChronicleOptions.concurrencyScopeStrategy`, which is optimistic by default.

For provenance, wrap the write in `identityProvider.run(actor, () => causationManager.run(new CausationType('Dispatch'), { requestId }, () => log.append(orderId, shipped, { correlationId })))`. Use the responsible identity, not the compliance subject. Correlation is not a retry key. Normally scope all three once where the request starts; see [Identity, causation and correlation](typescript-provenance.md), which also covers renaming an identity.

For shared payload fields, configure `ChronicleOptions.fromConnectionString(connectionString, { eventEnrichmentProviders: [(content, ctx) => { if (ctx.event instanceof OrderPlaced) content.origin = 'checkout'; }] })`. Declare the field in the intended schema. Providers run in order on the serialized object, not the event instance; tags and envelope are separate.

For named tags, register `EventTagEnricher` objects (`getTags(context)`) in the `eventTagEnrichers` option; they run in registration order after the built-in enrichers, and throwing rejects the append. Mark an event class `@audience()` to make an audience mandatory (a missing audience throws `MissingAudience`), or a field to supply its value. Set `audiences` on `ChronicleOptions` to name, per source store, the audiences its implicit subscriptions accept. An audience is routing, not authorization; enforce access separately.

## Declared event source

```ts
@eventSource({ description: 'Order history', concurrency: ConcurrencyDimensions.eventSourceId })
@eventStream('Fulfilment')
class OrderEventSource {}
const definition = store.eventSources?.getFor(OrderEventSource);
const routed = await log.append(orderId, shipped, { eventSource: OrderEventSource, eventStream: 'Fulfilment', streamId: shipmentId });
```

`eventSource` accepts the class or registered name (by default the class name without a trailing `EventSource`). Inspect `all` or `getFor(name)` for streams. Both decorators accept description and concurrency flags (`none`, or bitwise combinations of `eventSourceId`, `eventSourceType`, `eventStreamType`, `eventStreamId`); override the source name with `name`. The route is checked before anything is sent and throws: `UnknownEventSource` (not registered), `EventStreamRequiresEventSource` (`eventStream` without `eventSource`), `EventStreamDoesNotBelongToEventSource` (stream not declared on the definition) or `EventRoutingContradictsEventSource` (explicit `sourceType` or `streamType` differs from the definition). Derived guards use the declared dimensions unless explicitly scoped. Two definitions with one name fail registration with `DuplicateEventSourceName`, a repeated stream with `DuplicateEventStreamName`. Named-tag batches with definition routing require the kernel to advertise support; otherwise `NamedTagsWithRegisteredEventSourceNotSupported` is thrown before anything is written. Use single appends then; do not strip tags.

## Unit of work

```ts
const unitOfWork = store.unitOfWorkManager.begin();
await store.eventLog.transactional.append(orderId, placed);
await store.eventLog.transactional.append(customerId, customerOrdered);
await unitOfWork.commit();
if (!unitOfWork.isSuccess) throw new Error('Order write refused');
// unitOfWork.getAppendResults(), getConstraintViolations(), getConcurrencyViolations(), getAppendErrors()
```

`transactional.append` and `transactional.appendMany(orderId, events)` only stage; commit and inspect the result before sending a successful HTTP response; `rollback()` discards. The unit is bound to the async call that began it.

- **Options when staging:** `eventSource`, `eventStream`, `streamType`/`eventStreamType`, `streamId`/`eventStreamId`, `sourceType`/`eventSourceType`, `subject`, `occurred`, `tags`, `namedTags`, `concurrencyScope`. Use one name of each pair.
- **Correlation:** the unit owns it; pass one with `begin(correlationId)`. `unitOfWorkManager.current` returns the active unit, `hasCurrent` tests for one and `tryGetFor(correlationId)` finds one by ID.
- **Atomicity:** a commit sends one batch per event sequence. Units spanning several sequences are separate appends; a later failure does not undo an earlier sequence.
- **Completion:** a committed or rolled-back unit cannot be reused (`isCompleted`); begin a new one to retry.

| Thrown when staging | Cause |
| --- | --- |
| `NoUnitOfWorkHasBeenStarted` | `transactional` used without `begin()` in this async call |
| `ConflictingConcurrencyScopesInUnitOfWork` | Two events for one source in one sequence carry different scopes; give them the same scope or none |
| `ConflictingAppendOptionNamesInUnitOfWork` | Both names of an option pair given with different values |
| `AppendOptionNotSupportedInUnitOfWork` | `correlationId`, `concurrencyScopes` or `eventSourceId` passed |
| `InvalidNamedTag` | A named tag has a blank name or null value |

The unit keeps the events it already held after any of these. A stale scope is not thrown: it appears in `getConcurrencyViolations()` after commit.

## Schedule a later fact

```ts
const result = await log.appendManyWithSchedules(
    [{ eventSourceId: trialId, event: granted }],
    [{ key: `trial:${trialId}`, due: expiresAt, eventSourceId: trialId, event: new TrialExpired() }]);
if (!result.isSuccess) { /* result.errors starts with SchedulesRefused, or SchedulesDelivering: retry */ }
```

The events and the schedules commit together or not at all; `result.schedules` reports each schedule. `scheduleAppend(key, due, eventSourceId, event, options?)` schedules alone (`isScheduled`, `status`, `revision`, `errors`); a pending key is replaced. `cancelScheduledAppend(key)` (`isCancelled`), `getScheduledAppend(key)` and `getScheduledAppends({ eventSourceId, state, limit })` manage them. In a unit of work, `unitOfWork.addScheduledEvent(eventSequenceId, schedule)` commits with its events and is refused without events for that sequence. A kernel without the capability throws `ScheduledAppendsNotSupported` before anything is sent.

## Wait for observers

`await result.waitForCompletion(5000)` or `waitForCompletion({ timeoutMs, signal })`. Inspect the returned `isSuccess` and `failedPartitions`; timeout or cancellation does not undo the append. For local instrumentation consume `for await (const operations of log.appendOperations) { for (const { event, result } of operations) recordMetric(event.eventType, result.isSuccess); }` in a separate listener, not a durable handler.

## Change history

```ts
await store.eventLog.compensate(position, withdrawn, { tags: ['correction'] });   // options: correlationId, tags, occurred
const completed = await store.eventLog.completeStream('Fulfilment', shipmentId);  // { isSuccess, sequenceNumber } or { isSuccess: false, error }
await store.eventLog.redact(position, 'Entered against the wrong order');
await store.eventLog.redactForEventSource(orderId, 'Erasure request', [OrderPlaced]);
await store.eventLog.copy(orderId, newOrderId, OrderPlaced);
```

Compensation appends a new linked fact; check its `AppendResult`. Use an ordinary corrective event for a new decision. Check `completed.isSuccess` before treating the stream as closed; `error` is `CompleteStreamError.AlreadyCompleted` or `DefaultStreamCannotBeCompleted` (only a named stream can be completed). Redaction removes content; copy returns a job ID, not proof of completion. For historical loading see [Import](typescript-import.md).

## Read back

```ts
const events = await store.eventLog.getForEventSourceIdAndEventTypes(orderId, [OrderPlaced]);
const later = await store.eventLog.getFromSequenceNumber(position, orderId, [OrderPlaced]);
const any = await store.eventLog.hasEventsFor(orderId);
const tail = await store.eventLog.getTailSequenceNumber(orderId);
const next = await store.eventLog.getNextSequenceNumber();
```

`getForEventSourceIdAndEventTypes` also accepts stream type, stream ID and source type in that order. Inspect each returned `content`, `eventType` and `context` (including bigint `sequenceNumber`, route, tags and provenance); compare against `position.value`. `getTailSequenceNumber` accepts source ID, source type, stream type, stream ID and event type constructors, all optional. `await log.getTailSequenceNumberForObserver(OrderObserver)` finds the relevant tail, not proof of delivery.

## Seed

```ts
@seeder()
class ProductCatalogSeeding implements ICanSeedEvents {
    seed(builder: IEventSeedingBuilder): void {
        builder
            .for('product-1', [added])
            .forEventSource('product-2', [added, priced])
            .forNamespace('demo').for('product-9', [sample]);
    }
}
```

Global seeds apply across namespaces unless scoped. Use stable source, content and multiplicity; removing a declaration does not remove history. Nothing needs calling: obtaining the store sends the seeds of every imported `@seeder` class with the store's other artifacts, and again after a reconnect. The kernel applies each seed once per namespace, so repeated startups add no duplicates. To keep seeds out of an environment, do not import the seeder module there (or exclude it with a `!` entry in `discoveryPatterns`). `store.seeding` offers the same builder for seeds added in code; follow it with `await store.seeding.register()`.

## Keyed appends, revisions and bounded reads

- `appendOnce(eventSourceId, event, key, options?)` and `appendManyOnce(eventSourceId, events, key, options?)` append under a stable key of 1 to 512 characters, with no personal data. The result says whether the call wrote the event (`wasAlreadyAppended`) and carries `idempotencyConflicts`. They reject with `IdempotentAppendsNotSupported` when the kernel does not support keyed appends.
- `revise(sequenceNumber, event)` requests a revision that keeps the original content in history. The kernel applies it asynchronously and enrichers do not run. It rejects with `RevisionsNotSupported` when the kernel serves no revisions.
- `getPage(request)` and `getLatest(count, filter?)` read bounded pages (1 to 1000), the latter newest first. `getMetadataAt(n)` reads metadata without payload; `getFromSequenceNumberWithErasedProperties(...)` adds erased property paths when available.
- Seeding: `for` and `forEventSource` take an optional routing argument, and `forEvents` seeds events that each carry their own source and routing.
- Unknown append outcome: `prepare(event)`, then `appendPrepared(eventSourceId, prepared)`; after an unknown result compare with `verifyContent(sequenceNumber, prepared, eventSourceId)`. `equal` proves only that matching content sits at that position, not that this attempt committed it: an earlier identical event also compares equal, so use it with a keyed append or another record of which attempt wrote the position. `unavailable` is never proof of a duplicate or of non-acceptance.
- Scoped or conditional closure: `completeStream(scope, expectedTailSequenceNumber?)`; check with `isStreamCompleted(scope)` and list with `getClosedStreams(within?)`. An older kernel rejects with `ClosedStreamScopesNotSupported`.

## Not supported in this SDK

- Operation builder: accumulate `EventForEventSourceId[]` locally then call `appendMany`.
- Framework response-completion hook: own and complete the unit in the Node handler.
- Manual reopening of a closed scope: `reopenedBy` lifts only a closure owned by a closing event, never a manual closure. Send the operator to the authorized repair workflow for the kernel.
- Import entry idempotency keys and arbitrary causation chains are not exposed; use a resumable import rather than assuming cross-import deduplication.
