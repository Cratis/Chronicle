<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/typescript.md -->
# Exercise a TypeScript backend

## Contents

- Setup
- Command scenario
- Command result assertions
- Appended events
- Seeding before the act
- Slice
- Decision and validator checks without the pipeline
- Authorization check and wiring check
- Query scenario
- Event scenario
- Read-model scenario
- Reactor scenario
- Occurrence scenario
- Graph scenario and graph substitutes
- Running kernel and HTTP host
- Not supported in this SDK

## Setup

Use this reference for Chronicle append, fold, reactor and real-kernel proofs. For setting up the Arc Node.js command, query and host pipeline itself, use `cratis-arc-testing-typescript` (where installed); the Arc snippets here show how its results fit Chronicle proofs. Use the project’s own test runner.

| Package | Harnesses |
| --- | --- |
| `@cratis/arc.testing` | `CommandScenario`, `QueryScenario`, `ObservableQueryScenario`, `ArcScenario`, `given`, `shouldHaveRuleFailure` |
| `@cratis/arc.chronicle/testing` | `ChronicleCommandScenario`, `ChronicleQueryScenario`, `ChronicleKernelScenario` |
| `@cratis/chronicle/testing` | `EventScenario`, `ReadModelScenario`, `ReactorScenario` |

- Arc scenarios build their pipeline lazily on first use; register fakes before that call where supported. Dispose each Arc scenario with `await scenario.dispose()`. The scenarios are runner-neutral: under Vitest, `node:test` or another runner, create the scenario, act inside a test and dispose in the runner's after hook. Chronicle-only `EventScenario`, `ReadModelScenario` and `ReactorScenario` have no `dispose` method.
- `for(...)` sees only the classes you pass to it. Pass the command, its validators, event types, read models and reducers. A class you never import cannot be discovered.
- Scenario inputs are encoded to Arc's wire shape, as over HTTP. Results are wire-shaped too, so a concept in `data` or `response` arrives as its primitive value.
- `given(Context, context => { ... })` creates one shared context object for a `describe`. The context class takes the suite in its constructor. Act once in `beforeAll` or `beforeEach`, and keep each `it` read-only.
- The names in the examples (`ShipParcel`, `ParcelShipped`, `Parcel`, `ParcelId`) are illustrative. Use the slice's own names.

## Command scenario

```typescript
import { CommandScenario } from '@cratis/arc.testing';

const scenario = CommandScenario.for(ShipParcel, ParcelWeightValidator);
scenario.services.addSingleton(carrierToken, fakeCarrier);
scenario.withContext({ principal: { id: 'clerk-1', roles: ['Dispatcher'], isAuthenticated: true }, tenantId: 'west' });

const result = await scenario.execute({ parcelId, weight: new ParcelWeight(2) });
result.shouldBeSuccessful();
await scenario.dispose();
```

- `CommandScenario.for(Command, ...artifacts)` creates the scenario.
- `services.addSingleton(token, instance)` keeps an instance you own. `addScoped(token, factory)` and `addTransient(token, factory)` register factories. A token is a `serviceToken<T>(name)` or a class. Register services before the first call.
- `extend(builder => ...)` installs anything else on the application builder before the first call.
- `execute(values)` runs authorization, validation, `provide()` and `handle()`. It accepts a command instance or its property values.
- `validate(values)` runs authorization and validation only. It never calls `provide()` or `handle()`.
- `withContext({ principal, tenantId, correlationId })` sets trusted request values. A principal is `{ id, roles, isAuthenticated, name?, claims?, scheme? }`. Omit the principal for an unauthenticated caller. Tenant and correlation id are fields of the same context.
- `withAllowedValidationSeverity(Severity.X)` changes which severity still lets the command run. The default is `Severity.Warning`.
- `withSerializationRoundTrip(false)` skips only the JSON stringify and parse step and keeps wire encoding. Leave it on, which is the default, to catch values that do not survive serialization.
- `context` is the mutable context object, for setting values after creation.

## Command result assertions

The result is the real `CommandResult` with chainable assertions:

| Assertion | Passes when |
| --- | --- |
| `shouldBeSuccessful()` / `shouldNotBeSuccessful()` | `isSuccess` is true / false |
| `shouldBeValid()` | No blocking validation result |
| `shouldHaveValidationErrors()` | An authored rule failed |
| `shouldHaveValidationErrorFor(text)` | A message **contains** the text (case-sensitive) |
| `shouldHaveValidationErrorForMember(member)` | A result concerns that member |
| `shouldHaveValidationErrorBecauseOf(reason)` | A result has that reason |
| `shouldBeAuthorized()` / `shouldNotBeAuthorized()` | `isAuthorized` is true / false |
| `shouldHaveExceptions()` / `shouldNotHaveExceptions()` | `hasExceptions` is true / false |
| `shouldHaveExecutedOperation(Type)` | An operation of that type finished `execute` |
| `shouldHaveCompensatedOperation(Type)` | An operation of that type finished `compensate` |
| `shouldHaveNoOperationInvocations()` | No operation was entered |
| `shouldHaveIndeterminateRecovery()` | The recovery status is indeterminate |

- Assert the field with `shouldHaveValidationErrorForMember('weight')`. `shouldHaveValidationErrorFor('weight')` passes for any message that contains the word.
- Reasons: `rule` (an authored rule, the default), `constraintViolation` and `concurrencyViolation` (Chronicle refused the append), and `validatorFailed` and `dependencyUnavailable` (infrastructure failures, not authored rules). `shouldHaveValidationErrors()` is not satisfied by `validatorFailed` alone. Assert that reason explicitly.
- Constraint by name: Chronicle puts the constraint id in `reasonDetail`, and the constrained property in `members` when it reports one: `result.validationResults.some(v => v.reason === 'constraintViolation' && v.reasonDetail === 'UniqueParcelLabel').should.be.true`.
- A denial reason is in `result.authorizationFailureReason`.
- Response: read `result.response`. It is wire-shaped.
- Exceptions: read `result.exceptionMessages` and `result.exceptionStackTrace`.
- `result.recovery` and `result.operationOutcomes` hold what the operation pipeline actually observed. They exist only on direct calls and scenario results, never over HTTP.
- `shouldHaveRuleFailure(result, { reason, member?, severity?, correlationId? })` checks any result that has `validationResults`, including `ArcScenario` results. It throws when the only failure is `validatorFailed` or `dependencyUnavailable`.

## Appended events

Use `ChronicleCommandScenario` from `@cratis/arc.chronicle/testing`. It runs the same Arc pipeline with an in-memory event log and needs no kernel.

```typescript
const scenario = ChronicleCommandScenario.for(ShipParcel, ParcelShipped, ShipParcelValidator, Parcel);
scenario.givenReadModel(Parcel, parcelId.toString(), aParcel({ status: 'packed' }));
const result = await scenario.execute({ parcelId, carrier: 'north' });

result.shouldBeSuccessful();
result.shouldHaveAppendedEvent(ParcelShipped, parcelId.toString(), event => event.carrier === 'north');
result.appendedEvents.should.have.lengthOf(1);
```

`aParcel` stands for the application's own builder.

- `result.shouldHaveAppendedEvent(Type, eventSourceId?, predicate?)` passes when at least **one** event from this execution matches. Call it once for each expected event.
- `result.appendedEvents` lists this execution's events in the order the command returned them. Each entry has `event`, `source`, `tenant`, `eventSourceType`, `eventStreamType`, `eventStreamId`, `subject` and `tags`. Use it for order, count and "appended nothing": `result.appendedEvents.should.be.empty`. Filter by `source` for one event source.
- `scenario.appendedEvents` lists every event appended since the scenario was created.
- For a refusal before commit, also assert that `result.appendedEvents` is empty.
- Register every event type the command appends. The in-memory log refuses an unregistered one. An unregistered read model fails the execution.

## Seeding before the act

On `ChronicleCommandScenario` and `ChronicleQueryScenario`:

- `given.forEventSource(sourceId, tenant?).events(...events)` seeds ordered history for a source. Reducers and supported flat projections fold it when the command reads the model. See Read-model scenario for the projection boundary. Register the reducer and read model as artifacts.
- `given.forEventSource(sourceId, tenant?).readModel(instance)` or `givenReadModel(Type, sourceId, instance, tenant?)` pins an instance. A pin wins over history for that type, source and tenant. It is a fixed value: later executions do not update it.
- The tenant defaults to `scenario.context.tenantId`, or `Default` when the context sets none. It is resolved when you call `.events(...)` or `.readModel(...)`.
- No pin and no history means no model. `commandReadModel(Type)` then rejects the command, and `commandReadModel(Type, { optional: true })` hands `handle()` a `null`.
- A command that injects `ChronicleReadModels` and calls `getById` or `findInstanceById` receives the pinned instance. `getAll` and the observe methods are not backed in memory.
- Set the caller or tenant on a Chronicle command scenario with `Object.assign(scenario.context, { principal, tenantId })`. It has no `withContext`.

## Slice

Not supported in this SDK as a separate harness. Compose it from `ChronicleCommandScenario`: seed with `given`, set `scenario.context`, `execute`, then assert the result and `appendedEvents`.

## Decision and validator checks without the pipeline

There are no decision helpers. To check the decision alone, construct the command and call `handle()` with explicit inputs. For a command with `provide()`, pass what `provide()` would return:

```typescript
const quote = Object.assign(new QuoteShipping(), { weight: new ParcelWeight(2.5) });
quote.handle(new RatePerKilogram(4)).value.should.equal(10);
```

A direct call runs neither validators, `provide()`, nor authorization. Check a validator through `scenario.validate(values)` with `shouldHaveValidationErrorForMember`. Use `cratis-specifications-test-typescript-behavior` (where installed) for direct specs.

## Authorization check and wiring check

Not supported in this SDK as helpers. To check authorization without handling, call `validate(values)` once with no principal, once with a principal that lacks the role, and once with one that has it. Assert `shouldNotBeAuthorized()` or `shouldBeAuthorized()`. These checks run Arc's real authorization stage, but not your authentication handler. For wiring, give each command at least one `CommandScenario` spec. A missing service then surfaces as a `dependencyUnavailable` result.

## Query scenario

```typescript
import { QueryScenario, ObservableQueryScenario } from '@cratis/arc.testing';
import { SortDirection } from '@cratis/arc.core';

const query = QueryScenario.for<{ id: string; label: string }[]>(ParcelListing, 'allParcels', ParcelRepository);
const result = await query.perform({}, { paging: { page: 0, pageSize: 10 }, sorting: { field: 'label', direction: SortDirection.Ascending } });
result.isSuccess.should.be.true;
result.paging.totalItems.should.equal(2);

const live = ObservableQueryScenario.for<{ id: string }[]>(ParcelListing, 'observeParcels');
const { emissions, completed, rejection } = await live.collect(1, 1_000);
emissions.should.have.lengthOf(1);
```

- `QueryScenario.for<T>(ReadModelClass, 'method', ...artifacts)` creates the scenario. `T` is the **wire** shape.
- `perform(arguments?, { paging?, sorting? })` returns the real `QueryResult`. Pages start at 0. Queries use `Warning` as the allowed severity.
- Assert the plain fields: `isSuccess`, `isValid`, `isAuthorized`, `isReady`, `data`, `paging` (`page`, `size`, `totalItems`, `totalPages`), `changeSet`, `validationResults` and `hasExceptions`. There are no `should…` helpers on query results.
- `QueryScenario.perform()` throws `StreamingQueryNotSupportedError` for a method declared `@query({ observable: true })`. Use `ObservableQueryScenario` for it. A method name that is not registered on the read model throws before the pipeline runs: add the missing artifact or fix the name.
- `collect(count, timeoutMs, arguments?, options?)` waits for up to `count` emissions. It fails at the deadline, which also covers opening the subscription. `timeoutMs` defaults to 5000. The subscription is always closed. `completed` is true only when a finite stream ended before `count`. A rejected open, such as a refused authorization or validation, is in `rejection`, not in `emissions`. Always assert the emission count.
- Both have `services`, `context`, `withContext`, `withSerializationRoundTrip`, `extend` and `dispose`, as for commands.
- For Chronicle state, use `ChronicleQueryScenario.for<T>(ReadModelClass, 'method', ...artifacts)` from `@cratis/arc.chronicle/testing`. It has the same `given`, `givenReadModel` and tenant rules as Seeding before the act, plus `services`, `withContext`, `withSerializationRoundTrip`, `extend`, `perform` and `dispose`. A keyed lookup with no pin and no history returns `null`. Its `perform()` rejects observable queries. To prove pushes from a Chronicle-backed query, subscribe through a live Arc host connected to a running kernel. Await the initial result, perform the change, then await the distinguishing emission with a deadline and close the subscription. `ChronicleKernelScenario` is a command harness; it does not observe queries.

## Event scenario

`EventScenario` from `@cratis/chronicle/testing` appends to an in-process event log.

- `new EventScenario(options?)` creates an isolated log. `artifacts: { eventTypes, constraints?, eventTypeMigrations? }` selects an explicit catalog; omit it for discovery. Nonempty `eventTypeMigrations` is unsupported. Use `constraints: 'disabled'` only to opt out deliberately; an explicit empty constraint catalog is not an opt-out.
- `clock: () => Date` fixes occurrence metadata; `correlationId: () => string` fixes correlation metadata.
- `eventStore`, `namespace` and `eventSequenceId` accept only the scenario defaults; omit them. Use a kernel for custom identifiers.
- `await scenario.given.forEventSource(id, appendOptions?).events(...events)` seeds ordered history; setup failures throw. Given events enter the log, but their results are not recorded in `results`.
- `await scenario.when.forEventSource(id, appendOptions?).event(event)` performs one append and returns one `AppendResult`.
- `await scenario.when.forEventSource(id, appendOptions?).events(...events)` appends an atomic batch and returns one `AppendResult` per input, in order. A constraint rejection commits none of the batch. Use this to prove all-or-nothing behavior, not multiple calls to `event(...)`.
- `append(id, event, options?)` is the direct single append; `appendMany(id, events, options?)` or `appendMany(entries, options?)` tests an atomic batch without the builder, including several sources when using `EventForEventSourceId` entries.
- `results` holds act-phase append outcomes, including refusals; inspect `isSuccess`, `sequenceNumber`, `constraintViolations` (`constraintId`, `message`, `details`), `concurrencyViolation` and `errors`.
- `appendedEvents` holds committed history, including givens; use the act’s results or compare against the start of the act rather than treating all history as newly appended. `then` exposes the same `results` and `appendedEvents` views.
- `eventSequence` or its default-log alias `eventLog` exposes log reads. No observer runs automatically. Unsupported operations throw `UnsupportedEventSequenceOperation`; use a kernel for transactions, observer progress, migrations or metadata and constraint shapes the harness rejects.

## Read-model scenario

`new ReadModelScenario(ReadModelClass, artifacts?)` from `@cratis/chronicle/testing` folds events through the read model's reducer or a supported projection: mostly flat shapes, plus a few exact shapes with children, including a fluent join on a string child identifier. Supply `artifacts` (`eventTypes`, `reducers`, `projections`, optional `readModels` and `globalForHandlers`) to isolate the catalog rather than discovering it.

- `scenario.given.forEventSource(id, appendOptions?).events(...events)` queues events and returns the scenario. `collectEventsFor(id, events, options?)` queues them without the builder. For non-default routes, use a kernel.
- `await scenario.instance` returns the one non-null model, or `null` when there is none; it rejects when more than one non-null model exists. One event source can populate several projection keys, so it says nothing about a particular key. Read one model with `await scenario.instanceForEventSourceId(key)`, passing the model key the projection resolves, which is not always the event source id. It returns `null` both for a removed model and for one never created.
- `await scenario.wasDeletedForEventSourceId(key)` reports the current deleted state: it is `true` when the latest state change the reducer or projection made for that key removed the model, even when the model never existed. Events the read model does not handle change nothing, so one seeded after a removal leaves the flag `true`; an event that recreates the model makes it `false` again. To prove that an existing model was removed, first assert it exists after the earlier events, then seed the removing event and assert the flag. In a reducer, returning `undefined` deletes the model, while returning `null` keeps a null state that is not deleted.
- You may seed more events after a read. The next read replays the complete seeded history, so read again to assert the new state. Seed order holds within each event source; a batch reducer receives only the events it subscribes to, one batch per source, so do not assert an order across sources.
- `scenario.observe(eventOrReactorScenario)` reads that scenario’s committed history afresh on each model read; reactor effects that were only recorded are not part of it. Select one observed scenario or seed events manually, never both.
- Not supported in this SDK: listing all instances, seeding an instance directly, match helpers and strict modes. Assert the instance with Chai. A projection shape or non-default route outside the in-process boundary throws `UnsupportedProjectionOperation`; a reducer filtered by tag, event source type or event stream type throws `UnsupportedReducerOperation`. Both mean the harness cannot prove that shape: test it with `ChronicleKernelScenario`.

## Reactor scenario

`new ReactorScenario(Reactor, options?)` from `@cratis/chronicle/testing` drives a registered reactor with ordered live deliveries. It records returned events without appending, executing or delivering them. Choose a live host with a kernel to prove that returned commands run, effects cascade, or a failed partition is retried.

- `given.forEventSource(id, appendOptions?).events(...events)` seeds and delivers earlier events; use it only when the earlier handler calls are part of the setup.
- `when.forEventSource(id, appendOptions?).events(...events)` appends one atomic input batch and awaits its delivery; an append refusal rejects the call.
- `given.page(...entries)` / `when.page(...entries)` deliver a page of `EventForEventSourceId` entries from several sources, e.g. to prove that one partition can defer while another is handled.
- Options include the Event scenario options above for the input log and metadata. `artifactActivator` supplies production-style per-delivery activation for dependency injection and cleanup. To give the reactor test doubles, build the instance from the requested type: `artifactActivator: type => ({ instance: new type(fakeGateway) })`. The activator is generic, so returning a fixed `new MyReactor(...)` does not type-check. Without an activator the reactor is constructed with no arguments.
- `servicesEventStore` supplies an explicit `IEventStore` test double for handler dependencies. The default supports the in-process event log, not read models or other store services, and rejects explicit appends of types this reactor subscribes to.
- `resultHandler(result, context, reactorType, eventStore, namespace)` is the application hook for a single-event handler’s return value. Return `true` to claim it without recording, `false` to fall through, or throw to fail delivery. The default recorder accepts registered events (including routed `EventForEventSourceId` wrappers), not commands or unknown values. A nonempty `commandTypes` option is rejected; use the hook to assert a returned command or a live host to prove its execution.
- `produced` holds recorded event payloads; `sideEffects` additionally gives `kind`, `value`, routed `target`, `triggeringContext`, `handler` and zero-based `deliveryIndex`. Setup effects are included, so separate them from effects of the act.
- `results` records each delivery’s `sourceId`, `partitions`, `handled` and `skipped` event contexts, `completed` and any `error`. `completed` is not a kernel checkpoint or proof that no partition failed or deferred.
- `partitionOutcomes` reports explicit failures or deferrals from batch methods: `methodName`, `partition`, `at` sequence number, `kind`, optional `error` and `retryAfterMilliseconds`. A throwing batch method rejects delivery; assert that rejection rather than expecting a reported outcome. Batch methods must not return side effects.
- `shouldHaveProduced(Type, predicate?)` requires a matching effect; `shouldNotHaveProduced(Type)` excludes that type. `shouldHaveFailed(partition)` and `shouldHaveDeferred(partition)` assert explicit batch outcomes for that source.
- `then` exposes `produced`, `sideEffects`, `results` and `partitionOutcomes`. `appendedEvents` exposes committed inputs and explicit appends to the scenario log, not recorded return values.
- `replay()` and `redeliver()` throw `UnsupportedReactorOperation`; the harness does not model checkpoints, retries, or replay scheduling. Only initial live delivery on the default event log is supported; filtered reactors, overlapping deliveries and further deliveries after a handler failure are rejected.

## Occurrence scenario

Not supported in this SDK. Test the reactor's effect with `ReactorScenario`. Test idempotency and failure recovery against a running kernel.

## Graph scenario and graph substitutes

Not supported in this SDK. Test graph-backed behavior against the real store in an integration test.

## Running kernel and HTTP host

**Kernel.** `ChronicleKernelScenario.for(Command, [artifacts], { connectionString?, timeoutMs? })` from `@cratis/arc.chronicle/testing` runs a command against a running Chronicle kernel. It creates a unique event store, so specs can run concurrently. Use it for aggregates, constraints, concurrency and projections outside the in-process boundary.

- `connectionString` overrides `ARC_CHRONICLE_TEST_URL`; supply one or scenario creation fails. `timeoutMs` is the positive observer-wait budget in milliseconds (default 10 seconds).
- `await scenario.given.events({ eventSourceId, event }, ...)` appends history and waits for affected observers. Rejected seeding or unsuccessful completion fails setup.
- `await scenario.execute(values)` runs the command. For writes through the Chronicle command pipeline it awaits observer completion after a successful append; a wait failure is not an append rollback. Assert command success before checking downstream state. The result includes `appendedEvents` read from the real log starting at the pre-command position and `shouldHaveAppendedEvent(Type, sourceId?, predicate?)`.
- `await scenario.shouldHaveReadModel(Type, id, predicate?)` performs one keyed lookup after the awaited seed or command. It returns the model or throws if missing or not matching. It does not wait, poll or subscribe.
- `store()` returns the real `IEventStore`; `eventStoreName` names the isolated store. Set the caller on `context` if needed, but leave its tenant at `Default`: the fixture’s store, seed and assertion helpers remain in `Default` if command context changes. `await scenario.dispose()` releases the scenario and client.

**HTTP.** Use `cratis-arc-testing-typescript` (where installed) for host and transport setup. `ArcScenario` takes the same options as `ArcServer` and delegates to a real server without a listener:

```typescript
const scenario = new ArcScenario({ commands: [defineCommand({ /* name, schema, validate, handle */ })] });
const result = await scenario.executeCommand('ShipParcel', { label: '' });
shouldHaveRuleFailure(result, { reason: 'rule', member: 'label' });
await scenario.dispose();
```

- `new ArcScenario(options, context?)` sets default context fields. Each call can override them.
- `executeCommand(name, input, context?)` and `validateCommand(name, input, context?)` run the direct command pipeline.
- `performQuery(name, input, context?, options?)` runs a query with optional paging and sorting.
- `observeQuery(name, input, context?, options?)` opens a live session with `rejection`, `current()` and `close()`. Always close it.
- `handle(request)` sends a standard `Request` through the full HTTP pipeline, including the configured authentication handlers. Use it for the route, the host and authentication.
- `server` exposes the underlying `ArcServer`. If you passed your own `ServiceRegistry`, dispose it yourself.

## Not supported in this SDK

- **Fix the clock or pin a generated value on an Arc scenario.** Pass the value in the command input, or register a fake of the application's clock or id service on `scenario.services`. `EventScenario` alone takes a `clock` option.
- **Register services on `ChronicleCommandScenario` or `ChronicleKernelScenario`.** Neither has `services` or `extend`. Prove a service-dependent decision in a `CommandScenario` or direct spec, and keep the Chronicle scenario for the append.
- **Exact rejection message, constraint or concurrency helpers on command results.** Assert stable `validationResults` metadata such as `reason`, `reasonDetail` and `members`.
- **Ordered or any-order appended-event helpers, tail sequence number, completed stream.** Assert `result.appendedEvents` directly. A completed stream needs the kernel.
- **Constraints, concurrency and aggregates in `ChronicleCommandScenario`.** None of them are enforced, and `commandAggregate` fails the command. A uniqueness spec that passes there proves nothing. Use `ChronicleKernelScenario`.
- **Decision reads, simulated store refusal, competing appends.** Use `ChronicleKernelScenario`, executing twice to provoke the refusal.
- **Slice, decision helpers, authorization and wiring helpers, occurrence and graph scenarios.** Use the alternatives in the sections above.
- **Observable queries in the kernel scenario.** Subscribe through a live Arc host for push assertions. Use the scenario’s `store()` for other real-store reads that it does not wrap.
