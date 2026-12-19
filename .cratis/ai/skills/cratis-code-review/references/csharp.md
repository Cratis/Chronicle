<!-- cratis-ai-managed: skills/cratis-code-review/references/csharp.md -->
# C# code review reference

## Contents

- Setup
- Code analysis
- Application architecture
- Decision safety
- Dependencies, state and logging
- Specifications
- Style
- Performance, in passing
- Not supported in this SDK

Exact C# names for each review catalog item. Names in examples (shows, seats, guests) are illustrative.

## Setup

Nothing to install for review: the analyzers arrive with the packages.

- `Cratis.Arc.Core` (and so `Cratis.Arc`) brings the `ARC` analyzers; `Cratis.Arc.Chronicle` brings `ARCCHR`; `Cratis.Chronicle` brings `CHR`; `Cratis.Specifications` brings `CRSPEC`.
- `CRARCH` runs only where the project references `Cratis.Architecture.CodeAnalysis`.
- Every id with its default severity, grouped by area, and the ids that offer an editor fix: [csharp-diagnostics.md](csharp-diagnostics.md).

## Code analysis

- **Info stays invisible to a green build.** Info by default: `ARC0028`, `ARC0030`, `ARC0031`, `ARCCHR0011`, `ARCCHR0012`, `ARCCHR0013`, `ARCCHR0021`, `ARCCHR0026`, `ARCCHR0032`, `ARCCHR0034`, `ARCCHR0038`, `ARCCHR0040`, `CHR0025`, `CHR0062`. Read the build output for these on changed code.
- **Mode-dependent severity.** The read-protection mode (Decision safety) changes what reports: `ARCCHR0012` and `ARCCHR0026` rise to Warning under `On`; `ARCCHR0024` and `ARCCHR0036` report only under `Measure` or `On`; `ARCCHR0028` only under `On`; `ARCCHR0011` reports under `Off`; `ARCCHR0023` and `ARCCHR0025` report Warning or Info by case. A diagnostic absent under `Off` is not proof of safety.
- **Severity overrides.** `.editorconfig` `dotnet_diagnostic.<ID>.severity` can raise or silence a rule. A lowered or `none` severity is a suppression.
- **Suppressions.** `#pragma warning disable <ID>`, `[SuppressMessage(..., Justification = "...")]`, `<NoWarn>` and an `.editorconfig` downgrade each need a stated reason in the change. One without a reason blocks.
- **Generated code.** Source-generated files (`*.g.cs`, `obj/`) and the proxies generated from commands and queries are never edited by hand; fix the C# declaration.

## Application architecture

One example covers several items:

```csharp
// Values and identity
public record ShowId(Guid Value) : EventSourceId<Guid>(Value);
public record SeatNumber(int Value) : ConceptAs<int>(Value);
[PII] public record GuestName(string Value) : ConceptAs<string>(Value);

[EventType]
public record SeatReserved(SeatNumber Seat, GuestName Guest);

[Command]
[Roles(nameof(StaffRole.BoxOffice))]
public record ReserveSeat(ShowId Show, SeatNumber Seat, GuestName Guest)
{
    public Result<SeatReserved, ValidationResult> Handle(SeatingPlan plan)
    {
        if (plan.IsTaken(Seat))
        {
            return ValidationResult.Error("The seat is already reserved", [nameof(Seat)]);
        }

        return new SeatReserved(Seat, Guest);
    }
}
```

- **Commands.** `[Command]` record with a public `Handle()` (`ARC0002`–`ARC0004`, `ARC0007`). A refusal is returned: a `ValidationResult` (`ValidationResult.Error(message, members)`), or `Result<TValue, ValidationResult>` from `Cratis.Monads`; rules on input go in a `CommandValidator<TCommand>`. An ordinary throw is an exception outcome, not a refusal; only an exception implementing `IValidationFailure` becomes a validation failure. Don't wrap a synchronous result in `Task` (`ARC0010`).
- **Data for the decision** usually arrives as `Handle()` parameters: a read model, an `AggregateRoot` rehydrated for the command's event source, or a value returned from `Provide()` (`ARC0005` flags one `Handle()` never takes). `Handle()` may also call services, which stay outside the read guard, or load another aggregate by explicit id through `IAggregateRootFactory`, which guards only its own source. How a read model's key is chosen is under **Selecting the instance**. Under `On`, a raw Chronicle read or `GetDetached` in a command or its validator is a finding (`ARCCHR0028`); the analyzer does not follow helper calls, so check those by hand. Any method marked `[Unprotected("reason")]` silences `ARCCHR0028`, but at runtime only one on `Handle()` or `Provide()` lets raw reads in its body run, as advisory reads that guard nothing; the decision must not rely on them. In a validator the read is still refused. `AllowReads` is a finding even in an `[Unprotected]` body. A `Handle()` parameter of type `IDecisionReads` or `DecisionRead<T>` is a finding (`ARCCHR0040`). Replace a `DecisionRead<T>` with a plain read-model parameter only when that keeps the same key, route, optionality and protection: an application can register its own `DecisionRead<T>` factory, and outside `On` a `[ProtectedDecision]` command can need the token to keep its guard. Keep `IDecisionReads.Get<T>` for a key or stream route no read-model parameter can bind, such as another stream or source, with an `ARCCHR0040` suppression beside it giving a reason and a tracking-feature link. That suppression does not excuse `ARCCHR0028` or a read-protection downgrade. A reader moved into `Provide()` to avoid `ARCCHR0040` is a finding. A non-nullable read-model parameter means absence rejects (`ARC0006`); make it nullable when absence is a normal outcome.
- **Exception exposure.** `Cratis:Arc:ExposeExceptionDetails` (`ArcOptions.ExposeExceptionDetails`) defaults to true only in Development; a change that enables it elsewhere blocks. An `IExceptionResponseMapper` returning `ExceptionResponse(statusCode, errorCode)` maps an exception to an HTTP status and error code, still redacted; it is not a refusal.
- **Events.** `[EventType]` records (`CHR0021`), no nullable properties (`CHR0012`), no repeated type name as id (`ARCCHR0004`). The id defaults to the type name, so renaming an event without a declared id changes its identity. Reshaping: new shape `[EventType(generation: 2)]`, previous shape kept with `[EventTypeGenerationFor<TCurrent>(1)]`, plus an `EventTypeMigration<TUpgrade, TPrevious>` per step (`CHR0084`). A handler returns events; it never returns a nullable event (`ARCCHR0015`).
- **Values.** `ConceptAs<T>` records (`ARC0009`). An event-source identity derives from `EventSourceId<T>`, not `ConceptAs<Guid>`. One `EventSourceId<T>` property is the command's event source; with several, implement `ICanProvideEventSourceId` (`ARCCHR0002`). Use Chronicle's `[Key]`, never the data-annotations one (`ARCCHR0008`), and not on an `EventSourceId<T>` (`CHR0026`). Search for `record \w+\((Guid|string|int|long) Value\)` with no base type and judge each.
- **Read side.** Projections are pure (`CHR0015`, `CHR0016`, `CHR0019`). Don't restate defaults (`CHR0028` redundant `AutoMap()`, `CHR0029` same-name `Set().To()`). A reactor, reducer or projection without a declared id is identified by its type's full name: renaming or moving its namespace creates a new observer, and so does adding a declared id later.
- **Queries.** Exposed through a `[ReadModel]` query method (`ARC0001`, `ARC0014`), with concept-typed parameters (`ARC0015`). A custom route is `[Path("/api/...")]` on the command, read model or method, never ASP.NET Core `[Route]`.
- **Reactors.** A handler that returns events needs `[OnceOnly]` (`CHR0022`). One that runs `ICommandPipeline.Execute` needs `[OnceOnly]` or a `[Replay]` handler for the same event type (`ARCCHR0006`). `[OnceOnly]` on the class excludes the whole reactor from replay; on a method it skips that handler during replay. A reactor never reaches the event log itself (`ARCCHR0003`), holds no mutable state (`CHR0031`), and reads keyed state through `IReadModels`, not storage (`CHR0032`).
- **Cross-source rules.** An `IConstraint` with `Define(IConstraintBuilder)`, for example `builder.Unique(_ => _.On<SeatReserved>(e => e.Seat))`. Its name defaults to the constraint type's name; `WithName` sets it.
- **Authorization.** `Cratis.Arc.Authorization`: `[Authorize]` (`Policy`, `Roles`, `AuthenticationSchemes`), `[Roles(...)]` with `nameof` (`ARC0011`), `[AllowAnonymous]`. Anonymous with restricted on one declaration is `ARC0019`. ASP.NET Core's own attributes are not enforced without the ASP.NET Core integration (`ARC0020`).
- **Personal data.** `[PII]` (`details`, `SpecialCategory`, `Criminal`, `OperationalSecret`) on the event property and on each read-model property that projects it. Putting it on the concept type covers every use. `[Encrypted]` is the alternative, never both on one value (`CHR0053`), and neither goes on an `EventSourceId<T>` (`CHR0034`, `CHR0052`).
- **Audit exclusion.** `[NotAudited]` (`Cratis.Arc.Chronicle.Commands`) on a command or property keeps a secret value off the causation chain (`ARCCHR0009`). PII-marked values are already excluded.

## Decision safety

- **Mode.** `ReadProtectionMode` is `Off`, `Measure` or `On`. With `Cratis.Arc.Chronicle` the project mode is `On` unless the project sets `<CratisReadProtection>`; the value must be `Off`, `Measure` or `On`. `[ReadProtection(ReadProtectionMode.X)]` sets it on a command or an assembly. Restating `On` is redundant (`ARCCHR0032`).
- **Downgrades and bypasses, each needing a reason:**
  - `<CratisReadProtection>Off` or `Measure`.
  - `[ReadProtection(ReadProtectionMode.Off)]` on a command.
  - `[Unprotected("reason")]` on a command, read-model type or parameter. On `Handle()` or `Provide()` it covers only reads in the body, not parameters (`ARCCHR0034`). A bare `[Unprotected]` compiles, so the reason is the review check.
  - Runtime configuration under `Cratis:Arc:ReadProtection`. `MaximumMode` can only lower the mode. `StartupAdmissionCheck` `Off` and `RequireGeneratedMetadata` `false` weaken checks.
- **Selecting the instance.** For an ordinary Chronicle-backed read-model parameter, declare at most one lookup form: `[LookUpBy<TKeyProvider>]` (a key provider, such as the caller); `[LookUpBy(nameof(Property))]` (a named command property); or `[LookUpBy(nameof(sibling), nameof(SiblingModel.Property))]` (a property of another protected read-model parameter in the same `Handle()`, `Provide()` or validator constructor, under `On`). With none, the key is the command's event-source key, except that under `On` a single command property of the model's key type is used instead (several such properties are an error). A declared per-stream model always binds to the command's route and refuses `[LookUpBy]`. Without the Chronicle integration, Arc's own command-key rules apply. A key from another property, the caller or a related model therefore needs binding, not a manual lookup (`ARCCHR0023`, `ARCCHR0031`). The only exception is the reasoned `IDecisionReads.Get<T>` case under **Data for the decision**.
- **Explicit decisions.** `[ProtectedDecision]` opts a command into protected reads. Its validators must have a parameterless constructor and be constructed by Arc.
- **Appends.** A command never injects `IEventLog` (`ARCCHR0007`). It returns events, or `CompleteStream` to close a stream. When returning is impossible, use `IEventLog.Transactional`. An immediate append is refused under `On` even inside `[Unprotected]` (`ARCCHR0012`).

## Dependencies, state and logging

- **Lifetimes.** `IFoo` → `Foo` bindings by convention are transient. Mark `[Singleton]` or `[Scoped]` (`Cratis.DependencyInjection`) instead of hand registration, and `[IgnoreConvention]` to opt out.
- **Captive dependency.** A `[Singleton]` must not take the event store or anything from it, a MongoDB collection, database or client, a `DbContext`, or a read model by key. Make the type scoped or transient.
- **Scope validation.** Arc keeps `ValidateScopes` on in Development and `ValidateOnBuild` off. A change that turns scope validation off, or `ValidateOnBuild` on, is a finding.
- **No service locator.** Don't inject `IServiceProvider` (`CRARCH0007`). `IServiceScopeFactory` is only for a service the host resolves once.
- **Sets of implementations.** Take `IInstancesOf<T>`, or `IImplementationsOf<T>` for types (`Cratis.Types`), never `IEnumerable<T>` or a hand-kept list.
- **Logging.** Use `ILogger<T>` with `[LoggerMessage]` methods in an `internal static partial` log-messages class beside the type; follow the repository's file naming. No inline `logger.LogX(...)` in domain decisions.

## Specifications

- **Command results** (`Cratis.Arc.Testing.Commands`): `ShouldBeSuccessful`, `ShouldNotBeSuccessful`, `ShouldHaveValidationErrors`, `ShouldBeValid`, `ShouldBeRejected`, `ShouldBeDenied`, `ShouldBeAuthorized`, `ShouldNotBeAuthorized`, `ShouldHaveExceptions`, `ShouldNotHaveExceptions`, `ShouldHaveConstraintViolationFor(name)`.
  - `ShouldHaveValidationErrors()` and `ShouldBeRejected()` reject dependency-only failures, but either can pass for the wrong authored rule. Use `ShouldNotBeSuccessful()` and check the intended rejecting finding in `result.ValidationResults` (`Members` and severity), or assert a rule-specific rejection outcome. Set up unrelated requirements to pass so a different rule cannot satisfy the spec.
  - Use `ShouldHaveValidationErrorBecauseOf(reason)` when the reason distinguishes the case (for example `ValidationResultReason.ConcurrencyViolation`), or `ShouldHaveConstraintViolationFor(name)` to identify the actual constraint. `Rule` alone does not distinguish two authored rules.
  - `ShouldHaveValidationErrorFor(message)` matches a message fragment; `ShouldBeRejected(reason)` with a string matches the exact validation message. Use wording checks only when wording is the behavior.
- **Command scenario.** Create `new CommandScenario<TCommand>()` and call `await scenario.Execute(command)`. Seed with `scenario.Given.ForEventSource(id).Events(...)`. With Chronicle, assert `await scenario.ShouldHaveAppendedEvent<TCommand, TEvent>(id)`.
- **Event scenario** (`Cratis.Chronicle.Testing.EventSequences`). `new EventScenario()` discovers constraints. Seed history with `await scenario.Given.ForEventSource(id).Events(...)`; a rejected seed throws. Then `var result = await scenario.When.ForEventSource(id).Events(...)`.
  - Assert constraints by name with `result.ShouldHaveConstraintViolation(name)`, `ShouldHaveConstraintViolationFor`, `ShouldHaveConstraintViolations` or `ShouldNotHaveConstraintViolations`.
  - Also available: `ShouldHaveConcurrencyViolations`, `ShouldBeSuccessful`, `ShouldBeFailed`.
  - Observers do not run in an event scenario.
- **Await every Task assertion.** `ShouldHaveAppendedEvent` and `ShouldHaveTailSequenceNumber` return a `Task`. A discarded one never fails (`CHR0039` Error; `CHR0082` for scenario tasks).
- **Shape.** CRSPEC analyzers enforce spec shape: `should_*` facts, one specification per file, no shared-context mutation.

## Style

House style; with `Cratis.Architecture.CodeAnalysis` the `CRARCH` id in brackets enforces it.

- File-scoped namespaces matching the folder (`0017`); sorted `using` directives, none unused.
- `is null` and `is not null` (`0008`); `var`; string interpolation (`0009`); no explicit `private` (`0022`); no regions (`0005`).
- No `Async`, `Helper`, `Impl`, `Manager` or `Service` class postfix (`0003`), and no `Async` method postfix (`0019`).
- Custom exception types, never built-ins (`0002`, `ARC0012`), and never named `...Exception` (`0001`). The XML doc starts with "The exception that is thrown when …".
- XML documentation on every public member: multi-line `<summary>`, a `<param>` per parameter, `<returns>` on non-void, an `<exception cref>` per thrown type.
- If the repository uses a license header, every file carries it; a repository without one needs none. The file ends with one newline.

## Performance, in passing

- `.ToList()` before `.Where()`, or an `IEnumerable<T>` enumerated twice.
- `.Result` or `.Wait()` on a task (`CRARCH0013`).
- A collection loaded only for `.Count()`.

## Not supported in this SDK

- **Frontend items** (dialogs, theme tokens, component imports): not C#. Review them with the TypeScript reference.
- **Captive-dependency detector:** C# has none, and no startup graph check. Rely on Development scope validation plus this review. Scope validation cannot catch tenant data cached in a singleton.
