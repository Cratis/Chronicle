<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-command-results.md -->
# Prove a specific C# command outcome and its effects

## Contents

- Arrange what the command reads
- Run and inspect
- Assert the reason, not only the refusal
- Assert what was appended
- Order the proof for a command with an external effect
- Check authorization without executing
- Check wiring across all commands
- Setup errors and their fixes

Names are illustrative; the application's own domain language replaces them.

Applies to `CommandScenario<TCommand>` with `Cratis.Arc.Testing.Commands` and, for events, `Cratis.Arc.Chronicle.Testing.Commands` imported. Configure the scenario in `Establish`, execute once in `Because`, and dispose it in `Destroy`.

## Arrange what the command reads

Set everything here before the first `Execute` or `Validate`. The caller and pinned generated values cannot change after that call.

- **History.** `_scenario.Given.ForEventSource(id).Events(first, second)` supplies the events the command decides on. Where they land depends on the scenario's mode, which the scenario selects from the command type when it is constructed:

  | Mode | The scenario is in it when | `Given...Events(...)` | `_scenario.EventScenario` |
  | --- | --- | --- | --- |
  | Decision | The command's read protection is `On` or `Measure`, or it carries `[ProtectedDecision]`, or a `Handle()`/`Provide()` parameter or a discoverable validator's constructor takes `DecisionRead<T>`, `IDecisionReads`, `IStreamReads`, `StreamDecision`, a per-stream read model or a guarded generated value | Enters the one log that injected read models, event-log reads, constraints and the commit all use | Throws `EventScenarioUnavailableInDecisionMode` |
  | Legacy | Read protection is `Off` for the command and none of those dependencies is declared | Feeds only the read models injected into the command; never enters the event log | `EventScenario.Given` fills only the log, which event-log reads and constraints see; injected read models do not see it |

  When the Chronicle build props are imported, an unset `CratisReadProtection` defaults the command assembly to `On`. Without a command or assembly declaration, it resolves to `Off`. `[Unprotected]` sets rollout to `Off`; otherwise the command declaration overrides the assembly declaration. An `Off` command still uses the decision store if it declares `[ProtectedDecision]` or a decision dependency. The runtime ceiling can lower enforcement without changing the scenario's store. Do not lower protection to make a spec pass.

  For a per-stream model, add `.OnRoute(route)` before `.Events(...)`, resolving the route from `_scenario.EventRoutes`; in legacy mode that makes `.Events(...)` throw `RoutedEventSeedingRequiresDecisionReads`. In legacy mode a command that needs a fact both in an injected read model and in the log needs it seeded in both places, and events the command appends never reach the `Given` seeds. An observable query shared with that scenario combines both histories, so a fact seeded in both is folded twice there.
- **A fixed read model.** `_scenario.Given.ForEventSource(id).ReadModel(instance)` pins the instance the command receives. A pin wins over seeded events for that model and key. It cannot back a `DecisionRead<T>` parameter (`PinnedReadModelCannotProvideDecisionToken`) or a per-stream model; seed events for those.
- **The caller.** `.WithClaims(new Claim(ClaimTypes.Role, "Dispatcher"))` runs the command as an authenticated caller with those claims, `.WithPrincipal(principal)` uses an existing `ClaimsPrincipal`, and `.Unauthenticated()` runs it anonymously. These set the principal authorization reads; they do not exercise login or token validation.
- **Server-generated values.** `_scenario.PinGeneratedValue("orderId", id)` fixes a generated parameter so the spec can assert it. When the exact value is irrelevant, call `.AllowGeneration()`. With neither, `Execute` returns a result carrying a `GeneratedValueNotPinned` exception instead of running the command.
  To pin a value generated for a command this one triggers, name both type arguments: `PinGeneratedValue<TCommand, TOtherCommand>(name, value)` (an extension-block member, so the scenario's command type cannot be inferred). After execution, `_scenario.GeneratedValues.Last<T>(name)` returns the latest generated value with that name and type, and `.All<T>(name)` every one in resolution order, including nested commands.
- **Time and tenant.** `.Clock(instant)` fixes the received time and the `TimeProvider` the command sees; `.Tenant(tenantId)` sets the tenant the command runs in.
- **Services.** Register fakes in `_scenario.Services` before the first use. A scenario extender (`ICommandScenarioExtender`) can publish helpers through `_scenario.Context`; the Chronicle package uses this for `Given`, `EventScenario`, `EventLog`, `EventSequence` and `EventRoutes`.

When the spec comes from a Screenplay slice, map it directly: `given <Event>` becomes `.Events(...)`, `given readmodel` becomes `.ReadModel(...)`, and `then <Event>` becomes an appended-event assertion with a predicate. Assert every value the slice names and nothing it does not mention.

## Run and inspect

| Member | Use |
| --- | --- |
| `await Execute(command)` | Run the full pipeline once; accepts a `CancellationToken` |
| `await Validate(command)` | Run the pipeline filters only: no argument resolution, `Provide()`, `Handle()` or commit. Capture and assert the returned result directly |
| `LastResult` | The result of the most recent `Execute`; `Validate` does not update it |
| `Operations` | Snapshot of the operation invocations the command started |
| `await DisposeAsync()` | Release the scenario and its services |

Use `Execute` to prove that submitting a command is refused and appends nothing. The appended-event helpers inspect the last execution, not a validation-only call.

## Assert the reason, not only the refusal

| Assertion on `CommandResult` | Passes when |
| --- | --- |
| `ShouldBeSuccessful()` / `ShouldNotBeSuccessful()` | The result is, or is not, a success |
| `ShouldBeValid()` | `IsValid` is true |
| `ShouldHaveValidationErrors()` | A validation result is present; fails when every one is `DependencyUnavailable` |
| `ShouldHaveValidationErrorFor(message)` | A validation message contains the text (ordinal, case-sensitive); not a property lookup |
| `ShouldHaveValidationErrorBecauseOf(reason)` | A validation result has that `ValidationResultReason` |
| `ShouldHaveConstraintViolationFor(name)` | A result has reason `ConstraintViolation` and exactly that constraint name |
| `ShouldBeRejected()` | Validation rejected the command; `DependencyUnavailable` alone does not count |
| `ShouldBeRejected(reason)` | A validation message equals the reason exactly |
| `ShouldBeAuthorized()` / `ShouldNotBeAuthorized()` / `ShouldBeDenied()` | The caller was, or was not, authorized |
| `ShouldHaveExceptions()` / `ShouldNotHaveExceptions()` | An exception was, or was not, captured |

A concurrency conflict at commit surfaces as a validation result with reason `ConcurrencyViolation`: assert `ShouldHaveValidationErrorBecauseOf(ValidationResultReason.ConcurrencyViolation)`. Provoking one in a command scenario is framework verification, for an explicit need only (see Seeding before the act). For a command with a typed response, assert on the result's `Response` directly.

A repository can strengthen every result assertion in one place: a class implementing `ICommandResultAssertionPolicy` with a public parameterless constructor is discovered automatically, and its `OnAssertionPassed(assertion, result)` runs after each built-in assertion passes; it may throw to fail it, never turn a failure into a pass. Use it for a house rule such as "a rejection must name its member". The policy runs only after the `CommandResult` assertions in the table above. The decision helpers on a value returned by a direct `Handle()` call (`ShouldBeAccepted`, `ShouldBeRejected`, `ShouldBeEvent` and the others in [csharp-slice.md](csharp-slice.md)) never apply it, so a direct-call spec does not enforce the house rule: assert through a command scenario where it must hold.

Three false greens to rule out:

- **The rule never ran.** A read model the validator, `Provide()` or `Handle()` requires but the spec did not seed rejects the command before the rule runs, so `ShouldNotBeSuccessful()` passes without the rule. Seed the state and assert the rule's stable member, reason or reason detail. When missing state is the intended outcome, what the result carries depends on the command's effective read protection (`ValidationResultReason` is in `Cratis.Arc.Validation`):

  | The missing read | Result | Assert |
  | --- | --- | --- |
  | Effective `On`, a required (non-nullable) protected read-model parameter | Reason `Rule`, message `<ReadModel> does not exist.`, where `<ReadModel>` is the model's simple type name; the key is never in the message | `ShouldHaveValidationErrorBecauseOf(ValidationResultReason.Rule)` and `ShouldBeRejected("TripCapacity does not exist.")` on the same result, then `await ShouldNotHaveAppendedEvents()` |
  | `Off`, `Measure`, or an advisory (`[Unprotected]`) read | Reason `DependencyUnavailable` | `ShouldHaveValidationErrorBecauseOf(ValidationResultReason.DependencyUnavailable)` |

  Moving a command to `On` therefore changes this outcome. A spec that asserted `DependencyUnavailable` must assert the `Rule` reason and the exact message instead; do not lower the mode to keep the old assertion green. A bare `ShouldHaveValidationErrors()` or `ShouldBeRejected()` failed on a missing model before the move and passes after it, because `Rule` is an ordinary validation reason: it no longer tells a missing model from the rule under test. An explicitly nullable protected parameter is not rejected for a valid key with no instance; it receives `null`.
- **Authorization refused first.** Pair a refusal with `ShouldBeAuthorized()` when the caller should have been allowed.
- **The framework refused, not the rule.** For a constraint or concurrency rejection, assert the reason or the constraint name and that nothing was appended. Message text is presentation and changes; the reason and name are the contract. Check `Execute` as well as `Validate`: `Validate` runs the pipeline filters but skips `Provide()` and `Handle()`, so it cannot show what the command commits.

### Prove a refusal from `Provide()`

For example, if `Provide()` requires a reservation and returns `ValidationResult.Error("Reservation is missing", reasonDetail: "reservationMissing")` when it cannot supply one, use a valid command and an authorized caller with no reservation. Call `Execute`, assert `ShouldBeAuthorized()` and `ShouldBeRejected()`, check for a validation result with `ReasonDetail == "reservationMissing"`, and await `ShouldNotHaveAppendedEvents()`. Leave the reservation available in the accepted case. An empty provider result alone is not a refusal: the pipeline can still resolve handler arguments from other sources.

## Assert what was appended

These return `Task`; await each one.

| Assertion on the scenario | Passes when |
| --- | --- |
| `ShouldHaveAppendedEvent<TCommand, TEvent>(id)` | The captured appends contain a `TEvent` for that source |
| `ShouldHaveAppendedEvent<TCommand, TEvent>(id, e => ...)` | The same, matching the predicate; use a fresh source or baseline to exclude seeded matches |
| `ShouldHaveAppendedEventsInOrder(first, second)` | The last `Execute` appended exactly these events in this order |
| `ShouldHaveAppendedEventsInAnyOrder(first, second)` | The last `Execute` appended exactly these events in any order |
| `ShouldNotHaveAppendedEvents()` | The last `Execute` appended nothing to any source |
| `ShouldNotHaveAppendedEvents(id)` | It appended nothing to that source |
| `ShouldHaveTailSequenceNumber(expected)` | The highest captured sequence number equals `expected`; numbering starts at 0, so one event gives 0 |
| `ShouldHaveCompletedStream(eventStreamType, eventStreamId)` | The command completed that stream; an overload takes a `ClosedStreamScope` |

Always pass the source ID: an event appended to the wrong source is the defect a returned object hides.

## Order the proof for a command with an external effect

1. Call `Handle()` directly and assert the intent it returns.
2. Run the scenario with a fake for the adapter and assert the calls the fake received.
3. Force a real rejection at commit, such as a seeded constraint conflict, and assert the compensation.

On the `CommandResult`, `ShouldHaveExecutedOperation<T>()` and `ShouldHaveCompensatedOperation<T>()` prove that `Execute()` or `Compensate()` returned for at least one operation of that type. They do not prove the remote system undid anything; assert that on the fake. `ShouldHaveNoOperationInvocations()` asserts that no operation was started.

## Check authorization without executing

`CommandAuthorization` evaluates a command's authorization declaration for an explicit principal with Arc's real authorization and policy runtime, without running the pipeline. Pass a service-provider scope that has the application's authorization services registered.

```csharp
var result = await CommandAuthorization.For<HoldParcel>(scope.ServiceProvider, dispatcher);

result.ShouldBeAuthorized();
```

| Call | Use |
| --- | --- |
| `CommandAuthorization.For<TCommand>(services, principal)` | Evaluate the declaration alone |
| `CommandAuthorization.For<TCommand>(services, principal, command)` | Evaluate with a command instance, for policies that read it |
| `CommandAuthorization.ForContext<TCommand>(services, principal, context)` | Evaluate with a prepared `CommandContext` |
| `ShouldBeAuthorized()` / `ShouldBeDenied()` | The caller satisfies / fails the declaration |
| `ShouldBeUnsupported()` | The boundary cannot be evaluated standalone; `ReasonCode` says why. Prove through `CommandScenario`: a command behind an availability gate (`availability-gate`), `[RequiresApproval]` (`approval-required`), a custom command filter (`custom-filter`), and a refusal raised while resolving a read-model key (`read-model-key-resolution`). Prove through the HTTP host: a named authentication scheme or an active request (`host-required`). An unregistered policy (`invalid-configuration`) is a defect: correct the declaration or the policy registration. Unsupported is not a denial |

The check does not evaluate tenant-membership verification: when the provider has tenant membership registered and no earlier check has already stopped the evaluation, the outcome is Unsupported with `tenant-membership`; prove that boundary through the HTTP host.

The result also exposes `Outcome` (`Authorized`, `Denied`, `Unsupported`), `ReasonCode` (set when unsupported) and a `Message` safe to print. Use it for a matrix of roles and policies across commands; keep one pipeline scenario per command to prove authorization actually gates execution.

These are the `Unsupported` diagnostics. Inspection can stop before policy evaluation; evaluation itself can also return `Unsupported`. If multiple discovered filters make the check unsupported, the first encountered wins. Most causes lie in the command type or the provider, not in the caller, so one of them can turn every cell of a matrix for that command, or for that whole provider, into Unsupported:

| `ReasonCode` | Cause | Scope |
| --- | --- | --- |
| `context-invalid` | The supplied context has another command type, no command, another provider, or was already evaluated | This call |
| `approval-required` | The command carries `[RequiresApproval]`, whether or not an approval flow is registered | Every caller of this command |
| `host-required` | An HTTP request is active in the provider | Every command |
| `services-missing` | Arc's authorization services are not registered in the provider | Every command |
| `runtime-unsupported` | The provider's policy runtime is not Arc's own | Every command |
| `tenant-membership` | Tenant membership is registered in the provider | Every command |
| `availability-gate` | An availability gate gates this command | This command |
| `custom-filter` | The provider discovers any `ICommandFilter` that is not one of Arc's own, whether or not that filter would act on this command | Every command |
| `principal-unavailable` | The principal override and accessor in the provider do not return the supplied principal | Every command |
| `host-required` | The declaration names an authentication scheme | This command |
| `resource-required` | The declaration has a requirement evaluated asynchronously, such as a policy that reads the command, and no command instance or context was passed | This command; pass the instance |
| `principal-selection` | The runtime selected another authenticated identity than the one supplied | This command |
| `async-runtime-required` | A requirement needs an asynchronous authorization runtime the provider does not have | This command |
| `invalid-configuration` | Invalid or ambiguous authorization declarations or policy registrations | This command |
| `read-model-key-resolution` | Authorization encountered a read-model key-resolution denial; reproduce binding in a command scenario | This command |

A matrix therefore has two kinds of expected cell, and both are asserted with the verdict helpers, never by comparing `Outcome` or `Message` strings: `ShouldBeAuthorized()` or `ShouldBeDenied()` where the check can evaluate, and `ShouldBeUnsupported()` plus the `ReasonCode` where it cannot. An Unsupported cell is not a pass or a fail of the rule: add a `CommandScenario` or hosted spec for it. Expecting `Authorized` for a `[RequiresApproval]` command, or a role verdict from a provider that discovers a custom filter, is a wrong expectation.

If authorization and validation succeed, both `Execute` and `Validate` refuse a `[RequiresApproval]` command with no registered flow, with `IsAuthorized == false`; the handler does not run. `Validate` runs authorization and the validation filters and then that approval refusal; it never resolves arguments or runs `Provide()` or `Handle()`, so a refusal those raise is proven only with `Execute`.

## Check wiring across all commands

A scenario proves one invocation. `CommandWiring` checks every command's declarations against the application's configured, scoped service provider, so a `Handle()` dependency or a discoverable validator's constructor dependency that is not registered fails one spec instead of surfacing at run time.

```csharp
CommandWiring.ShouldBeExecutableIn(scope.ServiceProvider, typeof(HoldParcel).Assembly);
```

`CommandWiring` is in `Cratis.Arc.Testing.Commands`; no host is needed. Build a root provider with the application's ordinary registrations plus `ITypes`, the application's type universe: the one an Arc host registers, or in a plain spec a substitute whose `FindMultiple(typeof(IDiscoverableValidator<>))` returns the application's discoverable validators. Without `ITypes` the check reports a discovery problem instead of checking validators. `ChronicleCommandWiring` (`Cratis.Arc.Chronicle.Testing.Commands`) also needs the application's `IClientArtifactsProvider`. Create a scope in `Establish`, pass `scope.ServiceProvider`, and dispose the scope and root in `Destroy`.

| Call | Use |
| --- | --- |
| `CommandWiring.ShouldBeExecutableIn(services, assemblies)` | Check every concrete command in those assemblies |
| `CommandWiring.ShouldBeExecutableOf(services, commandTypes)` | Check named command types |
| `CommandWiring.FindWiringProblems(services, commandTypes)` | Return the problems instead of throwing |
| `ChronicleCommandWiring.` same three | Use instead when commands take Chronicle read models, event sources or decision reads as `Handle()` parameters |
| `CommandWiring` overloads taking `CommandWiringOptions` | Pass `new CommandWiringOptions { Rules = [...] }` with an `ICommandWiringRule` for a custom parameter resolver the check would otherwise report; the first applicable rule owns a parameter |

- A failed check throws `CommandsAreNotExecutable`; its `Problems` (also what `FindWiringProblems` returns) each carry `CommandType`, `Member`, `Parameter`, `Category`, `Guidance` and `Cause`. Follow the guidance; an empty selection or an assembly without commands is reported, never passed silently.
- An `ICommandWiringRule` declares `CoveredResolverTypes` and implements `Inspect(CommandWiringParameter)`, returning `CommandWiringVerdict.NotApplicable`, `CommandWiringVerdict.Supported`, or `new CommandWiringVerdict(true, category, guidance)` for a failure. It inspects metadata only; it never calls the resolver.
- It does not construct commands or run `Handle()`, `Provide()`, authorization or validation rules. Dependency factories and validator constructors do run: register test doubles for services whose activation has external effects.
- Passing proves declarations and activation, not behaviour, authorization or validation results; keep the command scenarios for those.
- A value only known per invocation, such as a `Provide()` result or a context-dependent generated value, is reported as needing context, not as proven.

## Setup errors and their fixes

Each of these means the arrangement is wrong; fix the spec, never catch or assert them. The table lists the ones thrown to the spec from the named call. A wrong pin surfaces differently: it is found while the command runs, so `Execute` returns an unsuccessful `CommandResult` carrying the message in `ExceptionMessages` instead of throwing, as for `GeneratedValueNotPinned`.

| Thrown | Cause | Fix |
| --- | --- | --- |
| `ScenarioPrincipalMustBeConfiguredBeforeInitialization` | `WithPrincipal`, `WithClaims` or `Unauthenticated` after the first `Execute` or `Validate` | Set the caller in `Establish`; use a new scenario for another caller |
| `ScenarioClockMustBeConfiguredBeforeInitialization` | `Clock(...)` after the first `Execute` or `Validate` | Set the clock in `Establish` |
| `GeneratedValuesMustBePinnedBeforeExecution` | `PinGeneratedValue` or `AllowGeneration` after the first command executed | Pin in `Establish` |
| `GeneratedIdentifierCollisionRequiresDecisionReads` | A pinned guarded generated identifier also has seeded events, in a scenario that is not in decision mode | Call `EnableDecisionReads()` on the new scenario before seeding and pinning (see [csharp-decision-reads.md](csharp-decision-reads.md)) |
| `PinnedPerStreamReadModelIsNotSupported` | `.ReadModel(instance)` for a per-stream model | Seed `.OnRoute(route).Events(...)` instead |
| `RoutedEventSeedingRequiresDecisionReads` | `.OnRoute(route).Events(...)` in a scenario that is not in decision mode | Seed the event without a route on its own event source, or declare the guarded read on the command |
| `EventsMustBeSeededBeforeExecution` | In decision mode, `Given...Events(...)` was called while the command was executing | Seed in `Establish` |
| `PriorEventCouldNotBeSeeded` | In decision mode, the store refused a seeded event, for example on a constraint | Seed history the application could really have produced |

| On the failed result | Cause | Fix |
| --- | --- | --- |
| `PinnedGeneratedValueHasWrongType` | The pinned value is not an instance of the generated parameter's type | Pin a non-null value of the declared type, such as the concept rather than its primitive |
