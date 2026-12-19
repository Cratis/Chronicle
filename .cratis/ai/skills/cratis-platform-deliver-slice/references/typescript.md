<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/typescript.md -->
# Deliver a slice in a TypeScript Node server

## Contents

- Layout
- Setup
- Deciding
- Serving
- Reactions
- Specifications
- Gates
- Not supported in this SDK

Names below (parking permits) are illustrative; use the application's own domain language.

## Layout

One folder per slice under the discovered root, one module per slice, specs beside it:

```text
Features/Permits/PermitId.ts                    shared concept (feature level)
Features/Permits/Issuing/Issuing.ts             command, validator, events, constraint
Features/Permits/Issuing/IssuePermit.proxy.ts   generated; never edit
Features/Permits/Issuing/for_IssuePermit/given/a_clerk.ts
Features/Permits/Issuing/for_IssuePermit/when_issuing/with_a_blank_plate.ts
Features/Permits/Active/Active.ts               read model, projection, queries
Features/generatedMetadata.ts                   generated; never edit
```

The route comes from the folder namespace and class name (`Permits.Issuing.IssuePermit` →
`POST /api/permits/issuing/issue-permit`). Use `@command({ namespace })` or `@path('/api/...')` when a
folder move must not change the public URL. The React screen lives in the web project, mirroring the
same path, and imports the `.proxy.ts` files.

## Setup

- Packages: `@cratis/arc.core`, `@cratis/arc.chronicle`, `@cratis/chronicle`, `@cratis/fundamentals`,
  `rxjs`, `@opentelemetry/api`, a host adapter (`@cratis/arc.express`, Fastify or Hono); dev:
  `@cratis/arc.proxygenerator`, `@cratis/arc.testing`, `@cratis/eslint-plugin-arc-core`, `vitest`, `tsx`.
- ES modules only: `"type": "module"`; `NodeNext` (relative imports end in `.js`) or `Bundler`.
- Standard TC39 decorators: no `experimentalDecorators`; add `ESNext.Decorators` to `lib`. Node type
  stripping cannot run decorators: develop with `tsx`, ship compiled output.
- Test setup imports `@cratis/fundamentals/reflection` and enables chai `should()`.
- The Chronicle integration is experimental; stay inside what this page shows.

```typescript
const builder = ArcApplication.createBuilder();
builder.useGeneratedMetadata(metadata);          // from Features/generatedMetadata.ts
withChronicle(builder, {});                      // reads Cratis:Chronicle {connectionString, eventStore}
await builder.discover(new URL('./Features/', import.meta.url));
const application = await builder.build();
```

`withChronicle` needs `eventStore` and exactly one of `connectionString` or `client` (code options
override configuration). `builder.withChronicle({...})` is the same after `import '@cratis/arc.chronicle'`.
Options: `completionTimeoutMs` waits for observers after each append; `readModelNamingPolicy` (Arc-owned
client only); `activateArtifactsInScopes` resolves reactors/reducers per delivery from Arc's container.
The wait does not narrow observers by appended event type: it counts every observer on that event log
in the command's event store and namespace (except kernel-owned reactors not subscribed there) and
waits for each to reach the tail of the append. One exception: when the append ends at sequence zero
(the log's first event), a currently subscribed observer with tag, event source type or event stream
type filters is skipped unless that event matches both its filters and its subscribed event types. A counted observer without a failed partition that stays behind the tail — for
example one that does not handle the last appended event — holds the wait until the timeout. A failed
partition ends the wait as soon as no other counted observer is outstanding. A timeout or a failed
partition makes the command report an exception; the append is not rolled back. Cancelling the command
after the append stops Arc's wait without reporting an error; the completion request already sent to
Chronicle is not cancelled. Set it only when every counted observer reaches the tail; otherwise
let the client tolerate read-model lag.

**Generated metadata is required for idiomatic code.** TypeScript erases parameter types; the generator
records them so `handle(service: Svc)` and `@query()` bind without explicit descriptors. Arc refuses to
start on stale metadata — regenerate after every change to a command, read model or validator. Without
it, mark every parameter: `@inject(...)` on `handle()`/`provide()`, descriptors on `@query(...)`.

## Deciding

```typescript
export class PermitId extends ConceptAs<Guid> { static readonly valueType = Guid; }
export class Plate extends ConceptAs<string> { static readonly valueType = String; }

@eventType()
export class PermitIssued {
    @field(Plate) plate: Plate;
    constructor(plate: Plate = new Plate('')) { this.plate = plate; }
}

@command()
@roles('Clerk')
export class IssuePermit {
    @key() @field(PermitId) id!: PermitId;
    @field(Plate) plate!: Plate;
    handle(): PermitIssued { return new PermitIssued(this.plate); }
}

@validator(IssuePermit)
export class IssuePermitValidator extends CommandValidator<IssuePermit> {
    constructor() { super(); this.ruleFor(c => c.plate.value).notEmpty().withMessage('A plate is required'); }
}

@constraint()
export class OnePermitPerPlate implements IConstraint {
    define(builder: IConstraintBuilder): void {
        builder.unique(u => u.on(PermitIssued, e => e.plate).withMessage('Plate already has a permit'));
    }
}
```

- Command: `@command()` class with public `handle()`; every `@field` is required unless `@optional()`,
  `@nullable()` or `@defaultValue(v)`. `POST <route>/validate` runs authorization and validation only.
- Event type: `@eventType()` takes the class name as identifier, so renaming the class changes it; pass
  an explicit id (`@eventType('PermitIssued')`) before renaming a stored event. Overloads add
  generation and tombstone.
- Event source key: `getEventSourceId()` wins, then the `@key()` field; with neither, each execution
  appends to a new UUID. Accepts a string, `Guid` or concept.
- Returned events: return one event, or an array of events (one batch). Do not call the SDK's append
  inside `handle()`; that append is outside the batch and survives a rejection.
- Response value: `tuple(event, value)` appends to the key and returns `value`;
  `tuple(eventSourceIdResponse(id), event)` appends to `id` and returns it.
- Another event source: `eventForEventSourceId({ eventSourceId, event, eventSourceType?, subject?, tags? })`.
- Routing defaults on the class: `@eventSourceType`, `@eventStreamType`, `@eventStreamId`
  (each `{ concurrency: true }` to guard the tail), `@eventSubject`.
- Input validation: `CommandValidator<T>` with `@validator(T)`; a concept-wide rule is
  `ConceptValidator<C>` with `@validator(C)`, applied wherever the concept appears.
- Rule over stored state: `@inject(commandReadModel(Model))` on `handle()` or `provide()` loads the
  read model for the key (missing → 400 unless `{ optional: true }`); in a validator,
  `await readModelForValidation(Model, { optional: true })`. For read-modify-write on history, use an
  aggregate: `@inject(commandAggregate(Type))`, which pins the replayed tail as a concurrency scope.
  `eventsWithConcurrencyScopes(events, scopes)` sets exact scopes (e.g. create once with
  `EventSequenceNumber.beforeFirst.value`). Read models lag the log; aggregates do not.
- Uniqueness: `@constraint()` + `builder.unique(...)` (`on`, `ignoreCasing`, `removedWith`,
  `withMessage`); "once per source": `builder.uniqueFor(EventType, message?)`. A violation becomes a
  400 validation result and nothing in the batch is appended.
- Refusal from code: return `rejected(validation(message, members))` or `denied(reason)` from
  `provide()` or `handle()`; nothing is appended.
- Authorization: `@roles(...)`, `@authorize(policy | { roles, policy })`, `@allowAnonymous()` on the class.
- Secret field: the command's field values are recorded in the causation of every appended event.
  `@notAudited()` (`@cratis/arc.chronicle`) on a public instance field withholds a password, token or
  key; personal data takes `@pii()` (`@cratis/chronicle/compliance`) instead. Do not rely on
  secret-looking field names being skipped.
- Command operation: return `tuple(event, new MyOperation())` (`CommandOperation` with `execute` and
  `compensate`); operations run first. If the command then fails, they are compensated in reverse order
  unless the append's outcome is unknown. A failed or timed-out completion wait also compensates them,
  although the events stay appended.

## Serving

```typescript
@readModel()
@fromEvent(PermitIssued)
export class ActivePermit {
    @field(PermitId) id!: PermitId;           // the event source id becomes `id`
    @field(Plate) plate!: Plate;

    @query({ observable: true }, service(ChronicleReadModels))
    static allActivePermits(models: ChronicleReadModels): Observable<ActivePermit[]> {
        return models.observeAll(ActivePermit, p => p.id.toString());
    }
}
```

- Use `@readModel()` from `@cratis/arc.core`. `@fromEvent` copies matching properties; richer
  projections are in `cratis-chronicle-project-view`.
- For a hand-written live list, return an RxJS `BehaviorSubject<T[]>` seeded with the current list; see `cratis-arc-expose-query`. For React, use `cratis-components-display-list` for `DataPage` or `DataTableForQuery`, and `cratis-components-submit-form` for `CommandDialog`.
- Reducer: `@reducer('', undefined, Model)` class with methods named the camelCase event name returning
  the next state (or `@handles(EventType)`).
- `ChronicleReadModels`: `getById`/`findInstanceById` (or `null`), `getAll`, `observeAll(type, key?)`,
  `observeById` (emits `null` on removal). `observeAll` keys by `id`; pass a key selector when `id` is
  a concept.
- Snapshot query: `@query()` returning a value or promise. Observable: return an `Observable`; with
  generated metadata `@query()` infers it, otherwise add `{ observable: true }`.
- Paging/sorting: return an array and Arc pages it in memory; for large sets take `queryOptions()` and
  return `queryPage(items, totalItems)`.

## Reactions

```typescript
@executeCommandsAsSystem('Notifier')
@onceOnly()
@reactor()
export class PermitNotices {
    permitIssued(event: PermitIssued, context: EventContext): SendPermitNotice {
        return new SendPermitNotice(context.eventSourceId, event.plate);
    }
}
```

- Reactor: `@reactor()`; a handler is the camelCase event class name, or any name with `@handles(Type)`.
- Follow-up command: return a command (or a non-empty array of only commands); Arc runs each through the
  full pipeline in order and fails the partition on the first failure. Returning events instead appends
  them through the SDK. Never mix the two. With a caller-owned client, pass
  `reactorResultHandler: reactorCommandResultHandler(() => app.server, eventStore)` before it connects.
- System roles: without `@executeCommandsAsSystem(...roles)` the command runs with no principal and an
  authorized command is refused.
- Once-only: `@onceOnly()` on the class excludes the reactor from replay; on a method, only that
  handler (`@replay()` supplies a replay handler). Redelivery after failure still repeats successes:
  make the follow-up idempotent. `@startAtTail()` skips history.
- Outside input: `app.server.execute(command, context)` or `executeCommand(name, input, context)` runs
  the same pipeline with an explicit principal, tenant and correlation.

## Specifications

```typescript
class a_clerk {
    scenario = ChronicleCommandScenario.for(IssuePermit, PermitIssued, IssuePermitValidator);
    constructor() {
        Object.assign(this.scenario.context, { principal: { id: 'clerk', isAuthenticated: true, roles: ['Clerk'] } });
    }
}

describe('when issuing with a blank plate', given(a_clerk, context => {
    let result: Awaited<ReturnType<typeof context.scenario.execute>>;
    beforeAll(async () => { result = await context.scenario.execute({ id: new PermitId(Guid.create()), plate: new Plate('') }); });
    afterAll(() => context.scenario.dispose());
    it('should refuse the plate', () => result.shouldHaveValidationErrorForMember('plate.value'));
    it('should append nothing', () => result.appendedEvents.length.should.equal(0));
}));
```

- `ChronicleCommandScenario.for(Command, ...artifacts)` (`@cratis/arc.chronicle/testing`) runs the real
  pipeline with an in-memory log; register every event, validator and read model as an artifact.
  Result: `shouldBeSuccessful`, `shouldHaveAppendedEvent(Type, sourceId?, predicate?)`,
  `shouldHaveValidationErrorFor(message)` / `...ForMember` / `...BecauseOf(reason)`,
  `shouldNotBeAuthorized`, `shouldHaveExecutedOperation`, `appendedEvents`.
- Given state: `scenario.given.forEventSource(id).events(...)` folds history into reducers and flat
  projections; `givenReadModel(Type, id, instance)` pins decision state. Seeds are not in `appendedEvents`.
- `ChronicleKernelScenario.for(Command, artifacts)` needs a kernel at `ARC_CHRONICLE_TEST_URL`; use it
  for aggregates, constraints, concurrency and `shouldHaveReadModel`.
- Read model (`@cratis/chronicle/testing`): `new ReadModelScenario(ActivePermit)`, then
  `.given.forEventSource(id).events(...)` and `await scenario.instanceForEventSourceId(id)`.
- Reactor: `new ReactorScenario(PermitNotices, { resultHandler })`, then
  `await scenario.when.forEventSource(id).events(...)`; returned events appear in `produced`
  (`shouldHaveProduced(Type, predicate)`); capture returned commands in `resultHandler` and return `true`.

## Gates

- Generate before building: source-mode generation reads the TypeScript project and artifact folder,
  not compiled server output. Run the proxy generator with `--project`, `--artifacts`, `--output` and
  `--metadata` (with `--use-proxy-file-suffix` for colocated proxies). Use `--check-metadata` in CI to
  detect stale server metadata; it does not check proxy drift.
- Build: the package's type-check/build script (`tsc` over the server project) with no errors.
- Specs: `vitest run <slice path>`; confirm the slice's specs were collected and passed.
- Lint: ESLint with the Arc rules catches misplaced decorators and missing keys.
- Running host: `/.cratis/commands` and `/.cratis/queries` are anonymous by default in Development and
  require authentication by default elsewhere. Set `introspection.requireAuthentication` to override,
  or `introspection.roles` (comma-separated) to require any listed role. Without Arc authentication
  or a native principal, default protected discovery is unmapped; explicitly requiring authentication
  or roles fails startup. `introspection.enabled: false` removes the catalogs, not identity discovery.

## Not supported in this SDK

- Code against model (`cratis screenplay conform`) — .NET source only; reconcile by hand with
  `contract-reconciliation.md` and use `cratis screenplay conform-namespace` against the running store.
- Publishing a command or query as an MCP tool — C# only; agents call the HTTP command or query.
- Automatic inbox routing for received facts — subscribe explicitly at start-up with
  `eventStore.subscriptions.subscribe(id, sourceStore, b => b.withEventType(Type))` and give the reactor
  the inbox sequence as its second argument (`@reactor('', 'inbox-<source store>')`); prove it against a
  running kernel, since `ReactorScenario` reads only the default event log.
- `ReactorScenario` does not support tag, event-source-type or stream-type filtered reactors, nor
  command classification — use a kernel-backed test.
- The in-memory command scenario does not enforce constraints or concurrency and cannot rehydrate
  aggregates — use `ChronicleKernelScenario`.
