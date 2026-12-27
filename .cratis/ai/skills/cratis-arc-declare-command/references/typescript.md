<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/typescript.md -->
# TypeScript: declare a model-bound Arc command

## Contents

- The default: a command class with `handle()`
- Input fields
- Dependencies and built-in values
- Outcomes
- Prepare values with `provide()`
- Command key and current state
- Command context
- Access and pipeline extensions
- Route and namespace
- Returned values consumed on the server
- Return Chronicle events
- Low-level definitions
- Not supported in this SDK

Prerequisite: `@cratis/arc.core` on a Node host built with `ArcApplication.createBuilder(...)`; the class is added with `builder.add(...)` or found by `builder.discover(...)`. The task names are illustrative: the application's own domain language replaces them.

## The default: a command class with `handle()`

```typescript
import { command, inject, key, roles } from '@cratis/arc.core';
import { field } from '@cratis/fundamentals';

@roles('dispatcher')
@command()
export class RegisterTask {
    @field(TaskId) @key() id!: TaskId;
    @field(TaskTitle) title!: TaskTitle;

    @inject(Tasks)
    handle(tasks: Tasks): TaskId {
        tasks.register(this.id, this.title);
        return this.id;
    }
}
```

Register before building: `const builder = ArcApplication.createBuilder(); builder.services.addScoped(Tasks); builder.add(RegisterTask); const server = await builder.build();`. Alternatively install the generated artifact metadata with `builder.useGeneratedMetadata(metadata)` to bind service parameters by type.

The class needs a public instance `handle()`, which may be inherited and may return a value or a promise. Decorated fields are the request body; Arc binds them before any of your code runs. Concepts are encoded as their primitive value.

## Input fields

`@field(Type)` from `@cratis/fundamentals` declares a field and its wire type. Fields are required by default. Arc core modifiers are independent: `@field(String) @optional() note?: string` permits omission; `@field(String) @nullable() reason!: string | null` permits explicit null, **not** omission; `@field(Number) @defaultValue(1) count!: number` supplies the missing value. Use `@field(String) @enumeration(TaskPriority)` to restrict the scalar to enum members of the same wire type. For a list supply the element type: `@field(Array, { genericArguments: [TaskLabel] }) labels!: TaskLabel[]`. Use a class documentation comment for a generated command summary.

## Dependencies and built-in values

Generated artifact metadata binds `handle()` parameters by type. Without it, TypeScript erases parameter types, so name one token or marker per parameter with `@inject(...)`, in signature order.

| Marker | Binds |
| --- | --- |
| A service token, such as `Tasks` | The service from the command's scope. |
| `abortSignal()` | The request's `AbortSignal`. |
| `commandContext()` | The current `CommandContext`. |
| `provided(Type)` | A value returned from `provide()`, matched by runtime type. |
| `commandReadModel(Type)` | The read model loaded by the command key. |

```typescript
@inject(Tasks, abortSignal(), commandContext())
handle(tasks: Tasks, signal: AbortSignal, context: CommandContext): void { /* ... */ }
```

For a custom marker, `const requestId = commandArgument('request ID', ctx => ctx.correlationId)` can be used as `@inject(requestId)` on either method. Prefer fixed named parameters; do not rely on inference for default or rest parameters. A signature that is not covered fails `await builder.build()` with `Unbound handle parameters on <Type>.handle`, so run the build at startup. Use `@inject` only on `handle()` or `provide()`.

## Outcomes

| `handle()` returns | Result |
| --- | --- |
| Nothing | Success without a response. |
| A plain value, or `response(value)` | Success; the value is the response. |
| `rejected(...results)` | Refused as invalid with the results that block at the allowed severity. Needs at least one result. |
| `denied(reason?)` | Refused as unauthorized, with the reason. |
| `tuple(a, b, ...)` | Several simultaneous values: at most one is the response, every other must be consumed on the server. |
| Throws | A failed result. Exception details are hidden unless `exposeExceptionDetails` is enabled. |

```typescript
import { command, rejected, response, validation, type Outcome } from '@cratis/arc.core';

@command()
export class CloseTask {
    @field(TaskId) id!: TaskId;

    @inject(Tasks)
    handle(tasks: Tasks): Outcome<TaskClosed> {
        const task = tasks.byId(this.id);
        if (!task) return rejected(validation('The task does not exist', ['id']));
        return response(tasks.close(task));
    }
}
```

- An outcome is recognized only when `response`, `rejected` or `denied` created it; data that merely has a `kind` property is an ordinary response. `isOutcome(value)` checks a value.
- `Outcome<T>` is not serialized as a union. A business error object passed to `response()` is an ordinary success: every success path must have the same client-visible shape, or proxy generation refuses the command. Use one response type with an application-owned status field.
- Ordinary arrays are one value; only `tuple(...)` is split.

## Prepare values with `provide()`

`provide()` is optional. It runs on the same instance after authorization and validation and before `handle()`, never for a validate-only request. A plain return value becomes the first `handle()` argument, before injected services.

```typescript
@command()
export class RenameTask {
    @field(TaskId) id!: TaskId;
    @field(TaskTitle) title!: TaskTitle;

    @inject(Tasks)
    provide(tasks: Tasks) {
        return tasks.byId(this.id) ?? rejected(validation('The task does not exist', ['id']));
    }

    handle(task: TaskItem): void {
        task.title = this.title;
    }
}
```

For several prepared values, or values mixed with services, return `tuple(a, b)` from `provide()` and mark the handler: `@inject(provided(A), commandContext(), provided(B))`. Returning `rejected(...)` or `denied(...)` from `provide()` stops the command. `provide()` itself cannot consume a `provided(...)` token and cannot carry authorization decorators.

## Command key and current state

The key identifies what the command is about. No key is inferred from an unmarked `id` field. Resolution order:

1. A `CommandKeyResolver` registered with `builder.addCommandKeyResolver(token)`; `resolve(command)` returns a string or `undefined`.
2. A `getKey()` method on the command (`CanProvideKeyForCommand`).
3. The field marked `@key()`; a concept is unwrapped.

```typescript
@command()
export class AssignTask {
    @field(TaskId) @key() taskId!: TaskId;
    @field(String) assignee!: string;

    @inject(commandReadModel(TaskView))
    handle(task: TaskView): void { /* ... */ }
}
```

`commandReadModel(Type)` needs a registered resolver that owns the type; the Drizzle (eligible single-key models), MongoDB and Chronicle integrations provide them, and `builder.addReadModelForCommandResolver(token)` registers your own (`supports(type)`, `find(type, key, context)`). A missing model refuses the command as invalid; `commandReadModel(Type, { optional: true })` passes `null` instead. For an alternate key use a repository in `provide()`; the marker has no key override. A projected snapshot may lag; it does not protect a decision.

## Command context

| Property | Meaning |
| --- | --- |
| `operationName` | The namespace-qualified name of the command. |
| `command`, `key` | The bound instance and its resolved key. |
| `values` | Named values from context values providers; case-insensitive lookup. |
| `correlationId` | The execution's correlation ID. |
| `principal`, `tenantId` | The authenticated caller and resolved tenant, or `undefined`. |
| `allowedSeverity` | Maximum allowed severity; only higher severities block. |
| `signal` | Aborts when the caller disconnects. |

Bind it with `commandContext()`; that is the only way to get the `CommandContext`. `currentContext()` returns the request's execution context from anywhere inside the request (correlation, principal, tenant, signal), without the command members, and `undefined` outside a request. To add values to every command, implement `CommandContextValuesProvider` (`provide(command)` returns a map or record, or a promise of one), register the class as a service and call `builder.addCommandContextValuesProvider(token)`. For example, `provide() { return { channel: "dispatch" }; }` supplies `context.values.get("channel")`. Later providers overwrite names case-insensitively. Providers run before `provide()` and must not change business state.

## Access and pipeline extensions

Use `@authorize()` for authenticated access, `@roles('dispatcher', 'supervisor')` for a role gate (any listed role), `@authorize('DispatchPolicy')` for a named policy, or the options form `@authorize({ policy, roles, schemes })` to combine them. Use `@allowAnonymous()` only for deliberately public work. See `cratis-arc-authorize-request` (where installed) for host configuration. Put preflight rules in a command validator (`cratis-arc-validation-typescript`), not `provide()`.

For application-wide infrastructure, register the filter service, then use the matching builder stage:

- `builder.addAuthorizationCommandFilter(AccessGate)`: in `onExecution(ctx)` return `unauthorizedCommandResult(ctx, 'Access denied')` on refusal, otherwise nothing. `@authorizationCommandFilter()` is the discovery alternative.
- `builder.addCommandPipelineFilter(AvailabilityGate)`: in `onExecution(ctx)` return `commandFilterResult(ctx, { validationResults: [validation('Dispatch is paused')] })` on refusal. `@commandPipelineFilter()` enables discovery. This stage is not an authorization gate.
- `builder.addCommandExecutionScope(() => new TraceScope())`: implement `begin(context)` and `complete(context, result)` to bracket work. Do not assume external writes roll back.
- `builder.addCommandExecutionRunner(async (ctx, execute) => tracing.run(ctx.correlationId, execute))`: the hook for ambient per-command state (`AsyncLocalStorage.run`). Context values providers and global pipeline filters run before it and cannot see the state it sets; it wraps validators and a `defineCommand`'s own `filters` as well as preparation and handling, also on the validate-only route. `@command()` takes only `namespace` and `treatWarningsAsErrors`; per-definition `scopes` exist only on `defineCommand`, so decorated commands use a builder-level runner or `addCommandExecutionScope`.

HTTP permits warnings by default. A caller may tighten `X-Allowed-Severity` (for example `1` permits information but blocks warnings); it cannot allow errors. `@command({ treatWarningsAsErrors: true })` does not install a severity policy. Use error severity for an invariant that must block every caller.

## Route and namespace

The route combines the discovery namespace and the class name in kebab case under `/api`; `POST <route>/validate` is its validate-only sibling. `@command({ namespace: 'Tasks.Registration' })` fixes the namespace. `@path('/api/custom-path')` from `@cratis/arc.core` pins the URL when a folder move must not change it.

## Returned values consumed on the server

Return side effects next to the response with `tuple(...)` and let a response value handler process them.

```typescript
import { commandResponseValueHandler, injectable, type CommandContext, type CommandResponseValueHandler } from '@cratis/arc.core';

@commandResponseValueHandler()
@injectable(AuditLog)
export class AuditEntryHandler implements CommandResponseValueHandler {
    constructor(private readonly log: AuditLog) {}

    canHandle(_context: CommandContext, value: unknown): boolean { return value instanceof AuditEntry; }

    handle(context: CommandContext, value: unknown): void {
        this.log.record(context.correlationId, (value as AuditEntry).text);
    }
}
```

Add or discover the class (it is registered as scoped), or register a token and call `builder.addCommandResponseValueHandler(token)`. Every matching handler runs. A handler may return `rejected(...)` or `denied(...)`, never a response. Two values that no handler accepts fail the command. Set `incompatibleWithOperations: true` on a handler whose effects cannot be combined with command operations. For server-owned work return a `CommandOperation`, or `return tuple(operations(reserve, notify), this.id)` to run multiple operations in order and return only the ID. Ordinary operation arrays are not batches. See `cratis-arc-declare-operation` (where installed). Runtime custom handlers do not teach proxy generation to hide arbitrary types; use a recognized operation for a generated contract.

## Return Chronicle events

With `@cratis/arc.chronicle` registered, return the event; do not append it yourself.

| `handle()` returns | Result |
| --- | --- |
| A registered event | Appended to the command's event source. |
| An array of registered events | Appended in one batch. |
| `tuple(event, value)` | Event appended; `value` is the response. |
| `tuple(eventSourceIdResponse(id), event)` | Appended to `id`; `id` is the response. |
| `eventForEventSourceId({ eventSourceId, event, ... })` | Appended to that event source. For this entry only, optional `eventSourceType`, `eventStreamType`, `eventStreamId` and `subject` override the command's defaults, `tags` adds tags, and `occurred` sets the occurred time instead of the append time. |
| `eventsWithConcurrencyScopes(events, scopes)` | Appended with exact concurrency scopes. |

Register the integration before adding the command and its `@eventType()` artifacts: `withChronicle(builder, { eventStore: 'Dispatch', connectionString })`. Supply either a connection string or a client, not both. The source for unrouted events is an explicit response ID, otherwise the resolved command key (including Chronicle's `getEventSourceId()` resolver), otherwise a new UUID. Do not rely on a generated ID when updating existing history.

- Set command defaults with `@eventSourceType('Task')`, `@eventStreamType('Assignments')`, `@eventStreamId('main')`; each accepts `{ concurrency: true }` to include that dimension. For checked routing use `@eventSourceDefinition(TaskHistory, 'Assignments')` with a Chronicle source definition. It also accepts a registered name or lazy `() => TaskHistory`. Unknown streams and conflicting routing fail startup.
- `@eventSubject('dispatch')` supplies a default subject. Override a single fact with `return eventForEventSourceId({ eventSourceId: this.id, event: new TaskAssigned(), eventSourceType: 'Task', subject: this.assignee, tags: ['dispatch'] })` (string IDs here). An explicit source/stream replaces command definition routing; `eventStreamId` defaults independently. To mix rerouted entries with plain events, return one array: plain events keep the command's defaults, and the batch is appended once. The entry is branded, so only `eventForEventSourceId(...)` creates one; a lookalike object is not routed. To add a response or side effect, return `tuple(eventsArray, value)` with every event inside that one array. `@notAudited()` on a command field omits it from causation, not from the request or event payload.
- For create-only, `return eventsWithConcurrencyScopes([new TaskOpened()], { [this.id]: { eventSourceId: true, sequenceNumber: EventSequenceNumber.beforeFirst.value } })`. For update, use the revision actually read on the server. A scope can protect another source; exact scopes override the matching automatic check and require at least one event. Alternatively `@inject(commandAggregate(TaskHistoryAggregate))` loads an `AggregateRoot` by key; its applied events carry the loaded route's revision. See [typescript-aggregates.md](typescript-aggregates.md) for defining and using one.
- Nested commands sharing tenant, correlation ID and store stage one `appendMany` on the event log after outer success. Nested success is provisional; rejection discards the batch. A concurrency/constraint rejection stores nothing. An unknown or partial acknowledgment is a failure, not proof nothing was stored: reconcile before retry. Direct appends and other services are outside this boundary.

## Low-level definitions

Use `defineCommand` only for an existing Zod schema or when decorators are unsuitable. Register the definition once, not alongside an equivalent class:

```typescript
const close = defineCommand({
    name: 'CloseTask', namespace: 'Dispatch', schema: z.object({ id: z.string().min(1) }),
    authorization: { roles: ['dispatcher'] }, handlerDependencies: [Tasks],
    clientOutput: { output: { kind: 'string' } },
    async handle({ id }) { await (await currentServices().resolve(Tasks)).closeById(id); return id; }
});
const builder = ArcApplication.createBuilder({ commands: [close] });
builder.services.addScoped(Tasks);
```

Use `path` to pin the endpoint, `summary` to describe it, `authorize(input, context)` for a predicate, `validate` or `filters` for preflight rules, `validatorDependencies` for their services, `provide(input, context)` for the third handler argument, `scopes` for per-definition scope factories and `encodeResponse` to encode the remaining client value after effects. For an intentionally separate inline Chronicle append, `defineChronicleCommand` uses `client`, `eventStore`, `namespaceForContext` and `produce` instead of `handle`; it does not join the model-bound batch.

## Not supported in this SDK

- No explicit-offset field annotation. Accept a string and validate the complete timestamp including offset before converting to `Date`.
- No generated parameter/capture mechanism. Generate a fresh identifier once in the handler (or accept a caller-generated ID when part of the contract).
- No returned stream-completion marker. Arrange completion separately after confirmed commit; do not replay the command to retry completion.
- No per-command endpoint-group, protocol-only or exclude-from-discovery annotations. Keep internal work in an undecorated service and register only the intended public commands.
- No controller action-command adapter. Use the model-bound class or an explicit definition for an Arc command; use a separate host route for a raw HTTP contract.
