<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-reactors.md -->
# Prove a C# reactor's or occurrence handler's effect

## Contents

- Reactor scenario
- Reactor scenario members
- Route filters in the scenario
- Batches across sources
- ReactionSlice
- Occurrence scenario

Names are illustrative; the application's own domain language replaces them.

## Reactor scenario

`ReactorScenario<TReactor>` (namespace `Cratis.Chronicle.Testing.Reactors`) activates the reactor from `scenario.Services` and hands it each event once.

- Register fakes in `scenario.Services` before the first event. `Services` resolves constructor dependencies and service-typed handler parameters, and already includes logging, so `ILogger<T>` needs no registration. If you pass a pre-built `IServiceProvider` to the constructor, `Services` is ignored: register every dependency in that provider instead, or drop it and use `Services`.
- A reactor class that does not implement `IReactor` must be nominated in the scenario's `Defaults`, together with every event type it handles and every event type it returns, because `InMemoryClientArtifactsProvider` (`Cratis.Chronicle.Testing`) starts empty:

```csharp
var options = new ChronicleOptions();
options.ExplicitArtifacts
    .RegisterEventType<ParcelHeld>()
    .RegisterEventType<CustomerNotified>()
    .RegisterReactor<ParcelNotifier>();
var scenario = new ReactorScenario<ParcelNotifier>(new Defaults(new InMemoryClientArtifactsProvider(), null, options));
```

  Without the reactor nomination the constructor throws `InvalidExplicitArtifact`; an unregistered event type throws `TypeIsNotAnEventType` on delivery. A public method shaped as a handler (a registered event type, optionally followed by `EventContext` or `ReactorDelivery`) throws `InvalidReactorHandlerReturnType` when its return type is synchronous and unsupported, for example an unregistered event type. `void`, any `Task` (including `Task<T>`), a registered event type, `EventForEventSourceId`, `EventsWithConcurrencyScopes`, sequences of registered events, `EventForEventSourceId` or `object`, and any type a side-effect handler claims all pass. Events returned inside `EventForEventSourceId` are recorded without registration. With the default recorder (no explicit `IReactorSideEffectHandlers` passed to the constructor), a returned bare event whose type is not registered appears in `Produced` but not in `ProducedEvents`, so the ordered and destination assertions do not see it. Create new options and defaults for each independent run and never change `Defaults.Instance`: each scenario store keeps the registrations it had when it was created.
- A reactor method that returns a custom type, neither an event nor one of the shapes above, needs an `IReactorSideEffectHandler` whose `CanHandleReturnType` claims that type. Register it in `scenario.Services`, or in the pre-built provider when you passed one, before the first event; otherwise the scenario throws `InvalidReactorHandlerReturnType`. Then assert the returned value with `ShouldHaveProduced<T>`. With the default recorder the registration only makes the return type legal: the handler is never called, so prove what it does in a spec of the handler.
- A reactor that checks `EventContext.EventStore` or `EventContext.Namespace` sees the identity of the scenario's store, by default `testing` in namespace `default`. Pass `Defaults` built with the expected store and namespace, or an explicit `eventStore` that has them; its identity wins over the defaults. `Redeliver` keeps the occurrence's original context. See [csharp-events.md](csharp-events.md#control-time-and-artifacts).
- `await scenario.Given.ForEventSource(id).Events(...)` delivers the events. It does **not** build read models.
- A reactor method that takes a read model needs it declared: `scenario.Given.ForEventSource(id).ReadModel(instance)` or `.NoReadModel<T>()` for a deliberate `null`. Omitting both throws `ReadModelNotSeededForReactorScenario`, for nullable and non-nullable parameters alike; its message lists the keys already seeded for that type. When the reactor implements `ICanResolveReadModelKey`, seed or declare absence under the key it returns, not the triggering event source id.
- That guard applies to a parameter whose type has a discovered projection or reducer and that resolves to `null`, in the scenario's own store or an `EventStoreForTesting` passed as the constructor's `eventStore`. With any other explicit `IEventStore` the guard is off: the parameter is whatever that store resolves, and a scenario that seeded a read model throws `CannotSeedReadModelWithExplicitEventStore` when it delivers. Do not expect the missing-seed failure there.
- Delivered events carry `EventContext.Occurred` set to the current UTC time at delivery, not a fixed or seeded time. When a reactor uses `Occurred`, assert its effect relative to a time captured in the spec, never against a literal timestamp.
- A constructor dependency missing from `Services` throws `CannotActivateReactorForScenario`, naming the type. An exception thrown by a handler propagates to the spec as the original exception: capture it with `await Catch.Exception(() => scenario.Given.ForEventSource(id).Events(...))`.
- Assert returned events with `scenario.ShouldHaveProduced<T>(e => ...)` and `scenario.ShouldNotHaveProduced<T>()`. `ShouldHaveProduced` checks presence, not a count; `ShouldHaveProducedEventsInOrder(first, second)` checks the complete list.
- To prove a repeated delivery is harmless, record without delivering and deliver twice:

```csharp
var occurrence = await scenario.Given.ForEventSource(id).History(new ParcelHeld("depot-4"));
await scenario.Redeliver(occurrence);
await scenario.Redeliver(occurrence);

mailer.Sent.Count.ShouldEqual(1);
```

Assert the count on the provider fake, not the number of handler calls. This redelivery reuses the recorded context in process; it is not a replay or transport test.

A green `ReactorScenario` does not prove the application registers or subscribes the reactor. Verify discovery separately, against a running store, and report it as a separate result.

## Reactor scenario members

| Member | Use |
| --- | --- |
| `new ReactorScenario<TReactor>()` | Activate the reactor from `Services`; optional arguments supply a service provider, side-effect handlers or an event store, and a leading `Defaults` |
| `new ReactorScenario<TReactor>(services => ...)` | Register dependencies inline |
| `new ReactorScenario(reactorId, defaults)` | A reactor declared without a class; the same `Given` and `Redeliver` apply. The constructor does not validate the identifier: the first delivery throws `UnknownReactorId` when the identifier has no explicit fluent definition in the scenario's event store |
| `Given.ForEventSource(id).OnStream(eventSourceType, eventStreamType, eventStreamId)` | Deliver with the stream coordinates production would carry |
| `.Events(...)` | Deliver each event once |
| `.History(event)` / `.History(first, second)` | Record without delivering; returns `RecordedOccurrence` (`Event`, `Context`) values for `Redeliver` |
| `.ReadModel<T>(instance)` / `.NoReadModel<T>()` | Declare the read model a handler parameter receives |
| `Given.ForEventSourceId(id)` | Same as `ForEventSource(id)` |
| `Produced` | Events and commands the reactor returned, flattened, as objects; populated only when no explicit side-effect handlers were passed to the constructor (assert against those otherwise) |
| `ProducedEvents` | The same with `EventSourceId`, `EventSourceType`, `EventStreamType` and `EventStreamId` |
| `ShouldHaveProduced<T>()` / `(predicate)` | A `T` was produced, optionally matching |
| `ShouldHaveProduced<T>(eventSourceId)` | A `T` was produced for that source |
| `ShouldHaveProduced<T>((produced, e) => ...)` | Match on target coordinates and content together |
| `ShouldNotHaveProduced<T>()` | No `T` was produced |
| `ShouldHaveProducedEventsInOrder(first, ...)` | The complete cumulative list of produced events, in order, ignoring destinations and commands |
| `ShouldHaveProducedEventsInAnyOrder(first, ...)` | The same multiset in any order; duplicate counts still matter |
| `ShouldNotHaveProducedEvents()` | No events were produced; returned commands are ignored |
| `Redeliver(occurrence)` | Deliver a recorded occurrence again |

## Route filters in the scenario

The scenario delivers a given only when it matches the reactor's `[EventSourceType]`, `[EventStreamType]` or `[FromEventSource<T>(stream)]` filter, as the kernel would. The typed form takes its source type and stream type from the registered event source definition.

- A given without `OnStream(...)` carries `EventSourceType.Default` and `EventStreamType.All`, so a filtered reactor skips it silently. Seed with `Given.ForEventSource(id).OnStream(eventSourceType, eventStreamType).Events(...)` using the values the reactor declares.
- For a negative spec, seed a non-matching source type or stream type and assert `ShouldNotHaveProduced<T>()`. Stream ids do not narrow these filters. A skipped given still advances the sequence number.
- Tag filters (`[FilterEventsByTag]`) are not applied: an untagged given is still delivered. Never assert tag-based exclusion in the scenario; prove it against a running kernel.

## Batches across sources

`await scenario.Given.Page(new EventForEventSourceId(first, new ParcelHeld("depot-4")), new EventForEventSourceId(second, new ParcelHeld("depot-7")))` delivers events of several sources as one live page: each batch method is called once with the events it observes, in the given order; events no batch method observes reach the per-event methods one at a time.

- `PartitionOutcomes` lists the partitions a batch method reported, in order, each with `Partition`, `At`, `Kind`, `Exception` and `RetryAfter`.
- `ShouldHaveFailed(partition)` / `ShouldHaveDeferred(partition)` assert that a batch method failed or deferred that one source, while the rest of the batch succeeded.
- A batch method that throws fails every partition in its batch; the exception surfaces from the call that delivered the page.

## ReactionSlice

`ReactionSlice<TReactor>` (namespace `Cratis.Chronicle.Testing.Slices`) is the given/run/then shape: `new ReactionSlice<T>()` (or with `Defaults`), `.GivenEvents(id, events)`, `await Run()`, then chain `Then.ShouldHaveProducedEventsInOrder(...)`, `.ShouldHaveProducedEventsInAnyOrder(...)`, `.ShouldNotHaveProducedEvents()` or `.Should(scenario => ...)`. `Scenario` exposes the underlying `ReactorScenario<T>` for services, read models or history. Use the scenario directly for redelivery, pages or stream coordinates. The slice is `IDisposable`, not `IAsyncDisposable` like the command `Slice<TCommand>`: dispose it with `void Destroy() => _slice.Dispose();`. Disposing it disposes its scenario. After that, `GivenEvents`, `Run` and `Then` throw `SliceDisposed`; another `Dispose` does nothing, and `Scenario` still returns the disposed scenario, so do not use it.

## Occurrence scenario

`OccurrenceScenario<THandler>` (namespace `Cratis.Chronicle.Testing.Occurrences`) drives a trigger handler's deliveries, receipts, retries and recovery over isolated in-memory storage. Recording and delivery are separate acts, and advancing time never invokes a handler. `ImportRequested` stands for an attributed trigger and `ImportHandler` for its handler.

```csharp
using var scenario = new OccurrenceScenario<ImportHandler>();
scenario.Services.AddSingleton<IImportSource>(new FakeImportSource());

var recorded = await scenario.Record(new ImportRequested(), "import-42");
var outcome = await scenario.DeliverNext();

scenario.ShouldHaveAppended<ImportCompleted>();
```

| Member | Use |
| --- | --- |
| `Services` | Handler dependencies; register before the first operation |
| `Record(trigger, idempotencyId)` | Record an occurrence; the result carries its `Id` and `Status` |
| `DeliverNext()` | Run the next claimable delivery with a fresh handler; returns `Completed`, `Failed`, `LeaseLost`, `NothingDue` or `Delivered` |
| `DeliverNextFailing(exception)` | Record a handler failure and normal backoff without invoking the handler |
| `DeliverWithoutCompleting()` | Run the handler but leave the lease uncompleted, modeling a worker lost after its effects |
| `StatusOf(id)` | The durable snapshot: attempts, epoch, next attempt, receipts |
| `Time` | `ScenarioTime`; `AdvanceTo(snapshot.NextAttempt)` to pass a backoff, `Advance(...)` to expire a lease |
| `Replies.DropNext(DroppedReply.Append[, count])` | Lose the reply of the next committed append to prove retry does not duplicate; also `RecordEffectReceipt`, `RecordOccurrence`, `ClaimOccurrences`, `CompleteOccurrence`, `FailOccurrence`. `Replies.Dropped` counts the dropped replies |
| `EventStore` | The scenario's store, for a unit of work or direct appends |
| `ShouldHaveReceipt(effectKey)` | That effect receipt was recorded |
| `ShouldHaveAppended<TEvent>()` / `(predicate)` | The handler's events reached the event log |
| `ShouldBeQuarantined(id)` | The occurrence was quarantined |

The assertions are synchronous and read collected state; after mutating outside a delivery, await `StatusOf(id)` first.

For a handler or command spec that only needs a context, build one: `new OccurrenceContextBuilder().For<ImportRequested>().WithIdempotencyId("import-42").BuildDetached()`. A detached context owns no lease: receipts still deduplicate, but completing its lease returns `OccurrenceLeaseLost`. `For<T>()` throws `TriggerNotValid` when `T` has no `[Trigger]` attribute, and `OccurrenceScenario<THandler>` throws it when the handler does not implement exactly one `IOccurrenceHandler<TTrigger>` or that trigger type lacks the attribute. For a real lease use `await new OccurrenceContextBuilder(store.Time).For<ImportRequested>().WithIdempotencyId("import-42").RecordAndClaimIn(store)`. Further builder steps: `ForTrigger(id)`, `WithId`, `Kind`, `RecordedAt`, `DueAt`, `Attempt`, `Epoch`. `RecordAndClaimIn` throws `OccurrenceContextCannotBeClaimed` unless attempt and epoch are at least 1 and the store holds no occurrence for that trigger yet; use a fresh store.

**Older store (edge case).** `EventStoreForTesting.Capabilities` selects what the in-memory store advertises: `Current()` (default), `Old()` (no optional capabilities) or `Unknown()` (compatibility check skipped or failed). After `scenario.EventStore.Capabilities.Old()` or `Unknown()`, capability-gated operations fail closed, for example `unit.UseEffectReceipt(key)` throws `EffectReceiptsNotSupported`. Use it only to prove how the application reacts to such a store. Event schemas are discovered when the store is constructed, so switching afterwards changes which operations are admitted, not the schemas already discovered. To choose the advertisement before discovery, create a `KernelCapabilitiesForTesting`, call `Old()` or `Unknown()` on it, and pass it to the store: `new EventStoreForTesting(null, artifacts, null, new ScenarioTime(), capabilities)`, where `artifacts` is the `IClientArtifactsProvider`.

The scenario replaces the background delivery shell with explicit calls. Restart, clustering and storage durability need a running store.
