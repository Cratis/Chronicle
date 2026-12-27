<!-- cratis-ai-managed: skills/cratis-code-review/references/csharp-diagnostics.md -->
# C# diagnostics by area

## Contents

- Arc core (ARC)
- Arc and Chronicle (ARCCHR)
- Chronicle client (CHR)
- Specifications (CRSPEC)
- Architecture (CRARCH)
- Editor fixes

Severity is the default: E Error, W Warning, I Info. Info never fails a build, even with warnings as errors, so a reviewer reads Info output on changed code.

## Arc core (ARC)

| Ids | Area |
| --- | --- |
| `ARC0001` E, `ARC0014` E, `ARC0015` W, `ARC0026` E, `ARC0029` W | Queries: method signature on the read model, no generic query method, declare a parameter as the concept instead of converting it in the body, explicit query declaration, a non-public static method is not exposed |
| `ARC0002` W, `ARC0003` E, `ARC0004` E, `ARC0007` W, `ARC0010` W | Command shape: `[Command]` on a command-like type, `Handle()` only on a `[Command]` type, a public `Handle()`, a record, no `Task` around a synchronous result |
| `ARC0005` W, `ARC0006` W | A `Provide()` value `Handle()` never consumes; a non-nullable command-scoped read model |
| `ARC0008` W, `ARC0009` W | Read models and concepts are records |
| `ARC0011` W, `ARC0019` W, `ARC0020` W, `ARC0021` W | Authorization: `[Roles]` argument by `nameof`, `[AllowAnonymous]` with `[Authorize]` or `[Roles]`, an ASP.NET Core attribute Arc does not enforce, a scheme that needs the ASP.NET Core host |
| `ARC0012` W, `ARC0013` W | A built-in exception thrown from an Arc artifact; a validator rule dereferencing a possibly-null concept member |
| `ARC0016` E, `ARC0017` E, `ARC0018` E | Command operations: operation method shape, `CommandOperations` for a batch, an operation that cannot get a generated invoker |
| `ARC0022` E, `ARC0023` E, `ARC0024` E, `ARC0025` W, `ARC0027` W, `ARC0028` I | Generated values: parameter type, only on `Handle()`, unique non-empty names, not supplied by `Provide()`, one generation contract, move inline generation to a parameter |
| `ARC0030` I, `ARC0031` I | A composite key needing accessor registration; command key properties read through reflection |
| `ARC0033` W, `ARC0034` W (off by default; enable with `dotnet_diagnostic.<id>.severity`) | A colocated specification file not wholly inside one `#if DEBUG` region; a command or query with no explicit `[Authorize]`, `[Roles]` or `[AllowAnonymous]` decision |

## Arc and Chronicle (ARCCHR)

`0030` and `0039` are unused.

| Ids | Area |
| --- | --- |
| `ARCCHR0001` E | Aggregate root event handler signature |
| `ARCCHR0002` W, `ARCCHR0008` W, `ARCCHR0010` W, `ARCCHR0022` W | Event source of a command: several candidate properties without `ICanProvideEventSourceId`, the data-annotations `[Key]`, a raw `Guid` response, a command-key aggregate on a generated append target |
| `ARCCHR0003` W, `ARCCHR0006` W, `ARCCHR0014` W | Reactors: reaching the default event log, executing a command without `[OnceOnly]` or a `[Replay]` handler, observing an undeclared stream |
| `ARCCHR0004` W, `ARCCHR0005` W | `[EventType]` id that repeats the type name; Chronicle artifacts present but Chronicle not wired up |
| `ARCCHR0007` W, `ARCCHR0015` W, `ARCCHR0027` W | Handler output: no injected `IEventLog`, no nullable event, a refusal branch returns registered events or acknowledges |
| `ARCCHR0009` W | A secret-looking command property without `[NotAudited]` |
| `ARCCHR0011` I, `ARCCHR0012` I | An unprotected plain read model in an event-producing command; an immediate append that bypasses a protected decision (Warning under `On`) |
| `ARCCHR0013` I | Route the command with its matching event source definition (`[EventSource<TDefinition>]`) so definition policies apply |
| `ARCCHR0021` I | For `EventForEventSourceId` overrides targeting a declared route, use the event source definition to preserve its concurrency policy and event context |
| `ARCCHR0016` W, `ARCCHR0017` E, `ARCCHR0018` W, `ARCCHR0020` W | Concurrency flag ignored with exact scopes; invalid `[EventStreamId]` template; template only resolved for commands; undeclared wrapper stream |
| `ARCCHR0019` W | A read-model fold that may be exposed as a query |
| `ARCCHR0023` W/I, `ARCCHR0024` W, `ARCCHR0025` W/I, `ARCCHR0026` I, `ARCCHR0028` W | Protected reads: unproven lookup key, a shape that cannot be protected (Measure, On), a keyless command reading Chronicle state, a Chronicle model read through MongoDB (Warning under `On`), a raw read or bypass (under `On`) |
| `ARCCHR0029` E, `ARCCHR0031` E, `ARCCHR0032` I | Conflicting protection; invalid `[LookUpBy]`; inert or redundant protection declaration |
| `ARCCHR0033` W, `ARCCHR0035` W, `ARCCHR0036` W | Aggregate and read model on one source; aggregate committed before the decision ends; unproven exact scope coverage (Measure, On) |
| `ARCCHR0034` I, `ARCCHR0038` I, `ARCCHR0040` I | Method-level `[Unprotected]` does not cover parameters; a stream guard widens to the source; prefer a read-model parameter over a reader or token |
| `ARCCHR0037` E | A per-stream read model not on the command route |
| `ARCCHR0041` W | A write to a Chronicle-backed read model through `IMongoCollection<T>`, `DbSet<T>`, `DbContext` or an EF bulk operation; append events instead |

## Chronicle client (CHR)

| Ids | Area |
| --- | --- |
| `CHR0001`–`CHR0003` E, `CHR0005` E, `CHR0007` E, `CHR0049` E, `CHR0050` E | Event types carry `[EventType]` (or `[EventTypeGenerationFor<T>]`, never both) wherever appended or observed |
| `CHR0012` W, `CHR0021` W | Events: avoid nullable properties; declare as records |
| `CHR0037` W, `CHR0084` E | Generations: migrations belong to one event type; every step has an `EventTypeMigration<TUpgrade, TPrevious>` |
| `CHR0008`–`CHR0011` E, `CHR0013` E, `CHR0014` E | Observed event types from one event store; no event store plus explicit sequence |
| `CHR0004` W, `CHR0022` W, `CHR0031` W, `CHR0032` W, `CHR0054` W, `CHR0083` W | Reactors: resolvable parameters, `[OnceOnly]` when returning events, no mutable state, no direct storage, supported return type, no `async void` |
| `CHR0006` W, `CHR0036` W, `CHR0051` W, `CHR0058` W, `CHR0059` E, `CHR0060` E, `CHR0065` W | Reducers and self reducers: signatures, no mutable state, nullable current model, discoverable fold |
| `CHR0015` E, `CHR0016` E, `CHR0019` E | Projections: no side effects, no imperative code in `Define()`, lambdas only access members |
| `CHR0017` E, `CHR0018` E, `CHR0020` E | Constraints: `CHR0017` the constraint's constructor takes `IEventLog` or `ICommandPipeline` (a constraint only declares rules; it never appends or runs a command); `CHR0018` a block-bodied `Define()` holds an imperative statement such as a conditional, loop or assignment as one of its top-level statements (only builder calls belong there); statements nested deeper, for example inside a callback, are not examined; `CHR0020` a property selector passed as an expression, as in `.On<TEvent>(e => e.Email)`, is not written as a plain member-access chain (a call such as `e => e.Email.ToLower()` is never run). The check is on the shape of the text only: it does not verify that the chain starts at the lambda parameter or names a property, so `e => e` and a chain rooted in a captured variable pass. Configuration callbacks such as the one passed to `Unique(...)` are not checked. A clean run of these three does not validate the constraint; read `Define()` |
| `CHR0023` W, `CHR0024` W, `CHR0025` I, `CHR0028` W, `CHR0029` W, `CHR0030` W, `CHR0040` W, `CHR0042` W | Mapping: parent key, unmapped property, AutoMap collision, redundant AutoMap or same-name `Set().To()`, empty child collection, duplicate context sets, join overriding a local write |
| `CHR0048` W | Clearing a non-nullable projection member is refused when building the projection. Use a nullable member for absence or set the intended value explicitly |
| `CHR0026` W, `CHR0027` E, `CHR0055` E, `CHR0056` E, `CHR0064` E | Keys and streams: redundant `[Key]` on `EventSourceId<T>`, ambiguous stream id, typed filter conflicts, invalid read-model stream |
| `CHR0062` I, `CHR0063` W | Concurrency: `CHR0062` the `Concurrency` dimensions declared on `[EventSource]` or `[EventStream]` are nonempty and omit `ConcurrencyDimensions.EventSourceId`, so the condition spans every event source within the remaining dimensions instead of guarding one (`ConcurrencyDimensions.None` is not reported); `CHR0063` a scope built from an event source definition is passed to a single-route append through the same definition but guards a different stream, reported only when both stream names are compile-time constants |
| `CHR0034` E, `CHR0035` E, `CHR0043` W, `CHR0052` E, `CHR0053` E | Compliance: no `[PII]` or `[Encrypted]` on `EventSourceId<T>`, reserved subject property, key redirection carrying PII, not both `[PII]` and `[Encrypted]` |
| `CHR0041` W, `CHR0045` W, `CHR0046` W, `CHR0057` W, `CHR0061` W/E | Inert filters, passive key redirection, one read model per artifact, unambiguous builder ownership (another visible builder warns; a proven conflict is an error) |
| `CHR0066`–`CHR0076` E, `CHR0077` W, `CHR0078`–`CHR0081` E | Graph elements and views; batch methods and `[Sink]` (`CHR0077`: a batch method matching an event type it does not observe) |
| `CHR0039` E, `CHR0082` W | Specs: an assertion or scenario task that is not awaited |

## Specifications (CRSPEC)

Ship with `Cratis.Specifications`. `CRSPEC0008` (a fact modifies the shared context) and `CRSPEC0009` (both lifecycle aliases for one phase) are errors. Warnings: `CRSPEC0001` `should_*` naming, `0002` one specification per file, `0003` no fact on a `given` context, `0004` a `should_*` method without a test attribute, `0005` no base lifecycle call, `0006` public specification, `0007` no `Because` on a `given` context, `0012` a fact calling a state-changing member on the shared context. Under the native specification runner its generator adds `CRSPEC0010` E (an `async void` fact or lifecycle method) and `CRSPEC0011` W (a non-public method on a constructed generic base type called through reflection, which is not trim or AOT safe; make it `public` or `internal`).

## Architecture (CRARCH)

Only when the project references `Cratis.Architecture.CodeAnalysis`. `CRARCH0012` (`async void`) and `CRARCH0014` (test types in production) are errors; the rest warn: `0001` exception type ends with `Exception`, `0002` built-in exception thrown, `0003` class postfix `Async`, `Helper`, `Impl`, `Manager` or `Service`, `0004` `Features` in a namespace, `0005` regions, `0006` logging not via `[LoggerMessage]`, `0007` `IServiceProvider` injected, `0008` not `is null`, `0009` not string interpolation, `0010` more than 7 constructor dependencies, `0011` more than 400 effective lines, `0013` blocking on async, `0015` static class not ending `Extensions`, `Converters`, `Ids`, `WellKnown` or `Defaults`, `0016` unused interface, `0017` namespace not matching folder, `0018` concrete type injected, `0019` `Async` method postfix, `0020` unhandled async call, `0021` `[Serializable]`, `0022` explicit `private`, `0023` untyped logger category, `0024` `[LoggerMessage]` outside an `internal static partial` `*LogMessages` class, `0025`/`0026` traces and metrics not through Cratis Fundamentals.

## Editor fixes

Most diagnostics need a manual change. These offer an editor fix. Some fixes are withheld when they cannot be applied, so a missing fix does not mean the code is right; an offered fix is not proof that the result is correct or compiles. Review the result and compile after applying one.

| Ids | The fix |
| --- | --- |
| `ARC0010` | Unwraps `Handle()` to a synchronous return |
| `ARC0011` | Rewrites the role literal to `nameof(<Enum>.<Member>)`. It takes the first matching namespace-level enum in the compilation with a member of that name (nested enums are not searched), writes the unqualified enum name and adds no `using`; check that it chose the intended enum and that the name resolves |
| `ARC0028` | Moves the inline generation to a `[GeneratedValue]` parameter, one expression at a time (no fix-all) |
| `ARCCHR0008` | Replaces the data-annotations `[Key]` with the Chronicle `[Key]` |
| `ARCCHR0010` | Changes the raw `Guid` response identity to `EventSourceId<Guid>` (no fix-all) |
| `ARCCHR0013`, `ARCCHR0021` | Switches to the event source definition |
| `ARCCHR0015` | Returns an event or an explicit validation rejection instead of a nullable event (no fix-all) |
| `ARCCHR0016` | Removes `concurrency: true` |
| `ARCCHR0019` | Opts the whole read model, partial declarations included, into explicit query selection and marks the methods that qualify as queries with `[Query]`; it adds no marker to fold-shaped `Create` and `Reduce` methods, but it never removes one: a fold that already carries `[Query]` stays an endpoint, so remove that marker by hand. It changes which endpoints exist; review the endpoint diff (no fix-all) |
| `ARCCHR0031` | Uses `nameof` for the suggested lookup property |
| `CHR0001`–`CHR0003`, `CHR0005`, `CHR0007` | Adds a bare `[EventType]` and may add a `using`. The namespace it imports is not always the client one; check that the attribute resolves to `Cratis.Chronicle.Events.EventTypeAttribute` and correct the `using` if it does not |
| `CHR0026` | Removes the redundant `[Key]` and keeps `[Subject]` |
| `CHR0028`, `CHR0029` | Removes the redundant `.AutoMap()` call or `.Set(...).To(...)` mapping |
| `CHR0062` | Adds `ConcurrencyDimensions.EventSourceId` to the declared dimensions. Apply it only when the condition should guard one event source; a cross-source condition is a valid choice and stays as written |
| `CHR0083` | Changes an `async void` reactor handler to return `Task`; not offered for overrides and interface implementations |
| `CRARCH0008` | Rewrites `== null` to `is null` and `!= null` to `is not null` |
| `CRARCH0009` | Rewrites a `Format` call with a literal format string to an interpolated string. It replaces the text `{0}`, `{1}`, … wherever it occurs, without parsing the format string: placeholders with an alignment or format specifier are left as they are, and an escaped `{{0}}` has its inner `{0}` replaced too. Check every placeholder and any escaped braces |
