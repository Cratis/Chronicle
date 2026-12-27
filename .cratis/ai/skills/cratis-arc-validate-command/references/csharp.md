<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/csharp.md -->
# C#: validate an Arc command

## Contents

- The default: a field rule
- Specify the rule
- Avoid
- When a rule throws
- Reuse a value rule
- Where each kind of check belongs
- Severity
- Read models as decision inputs
- Dates and malformed input
- Result details
- Not supported in this SDK

Prerequisite: `Cratis.Arc`; validators use FluentValidation.

For field operations, annotations, composition and scoped callbacks see [C# rule declarations](csharp-rules.md).

## The default: a field rule

Add the validator beside the existing `ScheduleDelivery` command in its feature slice. Arc discovers `CommandValidator<ScheduleDelivery>`; no dependency injection registration is necessary. Keep the file's existing namespace declaration; add the validator class below the command. Add `using Cratis.Arc.Commands;` for the base class and `using FluentValidation;` for the rule extensions unless those namespaces are already in scope.

```csharp
public class ScheduleDeliveryValidator : CommandValidator<ScheduleDelivery>
{
    public ScheduleDeliveryValidator()
    {
        RuleFor(command => command.Destination).NotEmpty();
    }
}
```

Derive from `CommandValidator<T>`, never FluentValidation's `AbstractValidator<T>` directly: Arc does not discover a bare `AbstractValidator<T>` for a command.

The execute pipeline applies blocking validation before `Handle`. A separate `/validate` request can provide early feedback, but is not needed to enforce the rule. For a one-off wiring check, execute the command with an empty destination. Expect `IsValid` and `IsSuccess` to be false, `ValidationResults` to identify `destination`, and no event to be appended. With `Aster`, expect success and one delivery.

A validator holds input rules only: presence, format, range and cross-field input, with no dependencies. Prefer the built-in rules (`NotNull`, `NotEmpty`, `Length`, `Matches`): the proxy generator projects them to the client, while a `Must` rule runs only on the server. A rule that depends on stored state is a decision: take the read model as a `Handle` parameter and return the refusal, or acquire and combine data in `Provide` first (see "Where each kind of check belongs"). An eligible Chronicle decision read guards the append only under **effective `On`**. Resolve the command first: `[Unprotected]` forces `Off`; otherwise use its read-protection declaration, then the assembly's, then `Off`. Projects importing `Cratis.Arc.Chronicle` build properties default the unset `CratisReadProtection` to `On`. Cap the resolved mode at `Cratis:Arc:ReadProtection:MaximumMode`; consult `ReadProtection:MaximumMode` only if the namespaced key is absent. In a committed-path test, advance the protected state after the read but before append. Expect a concurrency refusal and no event from the stale decision.

For a relationship rule, take the related model as a typed `Handle` parameter (for example, `[LookUpBy(nameof(CancelReservation.ReservationId))] Reservation? reservation`, from `Cratis.Arc.Commands`) and refuse in `Handle`. Check both existence and the relationship to the entity being changed. Nullable allows an absent instance; it doesn't turn an invalid key into a valid one. For a committed spec of this relationship rule, supply an existing reservation belonging to a different shipment: the command must still be rejected.

## Specify the rule

Give every rule a direct spec: construct the validator (it takes no dependencies) and assert with `ShouldAccept` / `ShouldReject` from `Cratis.Arc.Testing.Validation` (`ShouldAcceptAsync` / `ShouldRejectAsync` when the validator has `MustAsync` rules). These helpers always validate as a command, so they cannot reach a `WhenQuery` or `IsQuery()` branch: for that, build a `ValidationContext<T>`, call `SetQuery()` on it (from `Cratis.Arc.Validation`) and pass it to `Validate` or `ValidateAsync`. No pipeline, discovery or dependency resolution runs, so a failure points at the rule; see `cratis-specifications-isolate-behavior` (where installed). Add a `CommandScenario<TCommand>` pipeline spec only where wiring matters, such as discovery, authorization, read-model resolution, read protection or append constraints; see `cratis-specifications-exercise-backend`. There, assert the refusal with `ShouldHaveValidationErrors()` or `ShouldHaveValidationErrorBecauseOf(reason)`, not `ShouldNotBeSuccessful()` alone: that also passes for an exception, or for a decision whose read model the spec did not seed. Test a state rule through `Handle` with the read model as an argument, or through the pipeline when read protection or resolution matters.

## Avoid

- Do not throw from `Handle` for a missing field; attach the rule to that field.
- Do not register a validator per rule. Add operation-specific rules to the existing validator.
- Do not invent command members: `CommandContext` has `AuthorizedPrincipal`, not `User`. Read host identity from `ICurrentPrincipalAccessor`, and use `IHttpContextAccessor` only for ASP.NET data. Express a refusal as `ValidationResult.Error` or a typed event, not `CommandResult.Forbidden()` or a `CommandResult` returned from `Handle`.
- Do not give a validator constructor dependencies for a state rule; the rule belongs in `Handle` or `Provide`. Do not substitute a database lookup for a protected model parameter. For uniqueness across writers use an append constraint.
- Declare exactly one discovered validator per command, concept or model type, and put all rules for that type in it. A second one for the same type makes validator discovery throw, which stops an ASP.NET Core host at start-up, and it fails proxy generation.
- A plain `AbstractValidator<T>` for a command is worse than unused. When the command has no discovered validator the proxy generator still reads the plain one, so the generated client can enforce any of its rules the generator supports, while the server runs none of them.
- Give a validator exactly one public constructor. With several, Arc constructs the validator through the public constructor with the most parameters, under read protection `On` as well; outside `On` your own registration supplies the instance instead. Do not depend on that choice: stricter protected activation outside `On` refuses a validator that has more than one public constructor.

## When a rule throws

When a rule throws while Arc's command or query pipeline runs the validator, everything that validator would have reported is replaced by one `Error` with the message "The value could not be validated.", reason `validatorFailed` and no member. The exception is written to the server log only. The usual cause is a rule that reads through a member the request left out.

- In a command validator select the concept itself, `RuleFor(c => c.Code)`, never `RuleFor(c => c.Code.Value)`.
- In `Must`, handle a missing member explicitly, as a failed or a skipped check, instead of reading through it.
- Do not catch the exception inside the predicate and return `false`: that reports a fault as a business refusal.
- On the client, recognize the case by the reason, never by the message text.

Cancellation, a decision read that could not be acquired, an unavailable context value and an unavailable operation snapshot keep their own outcome; they are not turned into `validatorFailed`. Neither is a tenant-membership denial when strict membership is on or the operation's own membership read was denied: it stays an authorization refusal. A validator that MVC model validation runs for a controller body type gets no `validatorFailed` conversion: an ordinary exception propagates as a fault. A tenant-membership denial or an unavailable operation snapshot is still an authorization refusal there, answered with HTTP 403.

## Reuse a value rule

To require a nonempty value wherever `DestinationCode` is itself validated, put `public class DestinationCodeValidator : ConceptValidator<DestinationCode> { public DestinationCodeValidator() => RuleFor(name => name.Value).NotEmpty(); }` next to `DestinationCode`. Import `Cratis.Arc.Validation` and `FluentValidation`. `DestinationCode` contributes only supported literal, unconditional rules to generated clients; see the C# reference in `cratis-arc-generate-proxies` (where installed) for the extractable families.

## Where each kind of check belongs

| Check | Place |
| --- | --- |
| Input: presence, format, range, cross-field input | Rule on the field in the validator, no dependencies; built-in rules reach the client |
| Business refusal from state a read model holds | `Handle()` taking the read model as a parameter and returning `Result<TEvent, ValidationResult>` |
| Acquiring or combining data the decision needs (read models and services, including a service called with data taken from a read model) | `Provide()` on the command, which may itself refuse with `Result<T, ValidationResult>` |
| The decision on acquired data | `Handle()` taking the provided value as a parameter and returning `Result<T, ValidationResult>` |
| Early feedback on state before submission (opt-in hint) | Validator that takes a read model; see "Read models as decision inputs" |
| "Are you sure?" before a risky but permitted change | Validator rule with `.WithSeverity(Severity.Warning)` |
| An answer that must still hold at append | Eligible Chronicle read model parameter with effective protection `On` |
| An invariant of the store, such as uniqueness | Append constraint |
| A known exception type from code you cannot change (such as a vendor SDK) that callers should see as a finding, for every command that hits it | `ICommandExceptionMapper` that matches the exception type and returns a failed `CommandResult` with `context.CorrelationId` and `ValidationResult.Error(message, [member])` |
| A fault | Exception |

Exception mappers are discovered. Return `false` for any exception you don't own, and match on the type, never the message. The mapped result is still a failure, so execution scopes complete with it, and scopes that commit only on success do not commit pending work. The C# reference in `cratis-arc-invoke-command` (where installed) covers the contract.

A test that calls `Handle()` directly proves none of these guards; execute through the pipeline.

When a decision first needs data acquired or combined, keep loading and deciding apart. `Provide` reads read models and calls services, including a service called with data taken from a read model, and may refuse when something cannot be acquired. It matches the lookup's own signature, synchronous when the service is:

```csharp
[Command]
public record ApproveClaim(ClaimId ClaimId, Amount Amount)
{
    public Result<Claim, ValidationResult> Provide(IClaims claims) =>
        claims.Find(ClaimId) is { } claim
            ? claim
            : ValidationResult.Error("The claim does not exist.", [nameof(ClaimId)]);

    public Result<ClaimApproved, ValidationResult> Handle(Claim claim) =>
        Amount <= claim.Requested
            ? new ClaimApproved(ClaimId, Amount)
            : ValidationResult.Error("The approved amount exceeds the claim.", [nameof(Amount)]);
}
```

`Result<,>` is in `Cratis.Monads` and `ValidationResult` in `Cratis.Arc.Validation`. This example uses `Result<T, ValidationResult>` to return either a value or a refusal. `Provide` also accepts a bare `ValidationResult`, a sequence of findings or a `CommandResult` as a control signal. A waived warning is discarded and argument resolution continues. A validate-only request runs neither method, so the refusal costs nothing there. Under read protection `On`, read-model parameters of `Provide` and `Handle` are enrolled in the command's unit of work, so a concurrent append between read and write refuses the command; a decision read is never cached across requests, so it reflects every event appended so far.

## Severity

A result blocks when its severity is greater than the allowed threshold, and an allowed result is removed, not returned beside success. To show a warning the first request must block it.

- Without a declared policy only `Error` blocks.
- `X-Allowed-Severity` is capped at `Warning` on model-bound HTTP endpoints, so a client cannot waive errors by sending `3`. Relaxing that takes an explicit command or host setting.
- The command or assembly can declare a blocking floor. To block confirmed warnings, add `[BlockOnValidationSeverity(ValidationResultSeverity.Warning)]` to the command. Import `Cratis.Arc.Commands.ModelBound` and `Cratis.Arc.Validation`. A caller cannot weaken this floor.
- Without an explicit command or assembly severity policy, **declared** read protection `On` supplies an `Error` floor even if the runtime protection cap is lower. With that floor, `Error` and `Unknown` block.

A change that is permitted but needs the caller's confirmation is a warning rule in the validator, checked before anything is written. Do not perform the write and then return an advisory:

```csharp
RuleFor(command => command.Quantity)
    .LessThanOrEqualTo(100)
    .WithMessage("This is an unusually large order.")
    .WithSeverity(Severity.Warning);
```

Confirmation takes two requests with the unchanged command. The first allows only `Information` (`allowedSeverity: ValidationResultSeverity.Information`, or header value `1`), so the warning blocks and comes back in `ValidationResults` with nothing written. After the caller confirms, the second allows `Warning` (header value `2`); the rules run again, errors still block, and the handler runs. The default threshold already allows warnings, so a first request without the lower threshold executes straight away. The confirmation is a caller convention, not server-enforced consent.

For example, `await pipeline.Validate(command, allowedSeverity: ValidationResultSeverity.Information)` retains warnings and errors but never invokes the handler. Use `pipeline.Execute(command, allowedSeverity: ...)` for the actual decision. Model-bound HTTP exposes `POST <command-route>/validate`; both routes honor the integer header (`0` Unknown, `1` Information, `2` Warning, `3` Error). `[AllowCallerValidationSeverity(ValidationResultSeverity.Error)]` replaces the host `Command.MaximumCallerAllowedSeverity` cap for that command; `Command.IgnoreCallerAllowedSeverity = true` ignores the header even there. The floor on the command (including inherited policy) precedes the assembly floor; any floor also blocks Unknown. An undefined enum value in `[BlockOnValidationSeverity]` fails the command, and one in `[AllowCallerValidationSeverity]` fails any request whose `X-Allowed-Severity` header the host honors; neither loosens the policy. The model-bound HTTP endpoint applies the caller cap before it dispatches, so the cap holds for a replacement `ICommandPipeline` too. The blocking floor is enforced by Arc's own command pipeline; a replacement must enforce it itself.

MVC `[TreatWarningsAsErrors]` is a controller/action filter policy, not a model-bound command floor, and not a floor at all: a caller waives it by sending `X-Ignore-Warnings: true`. When a warning must never be waived, use a model-bound command with `[BlockOnValidationSeverity]`. Controller severity handling is in the `cratis-arc-declare-command` skill, `references/csharp-controller.md`.

## Read models as decision inputs

`[ReadModel]` marks a type; it does not load it. The provider that owns the type does: Chronicle, an EF Core `ReadOnlyDbContext` or MongoDB. Work out which one before debugging a missing instance, and tell apart no instance for a valid key, no provider for the type, and an invalid key. Declare the `Handle` or `Provide` parameter non-nullable when the decision needs the state, so absence refuses; use a nullable parameter only when the decision handles absence. A missing or removed materialized projection or reducer (including a passive reducer) returns null. A never-created `[Passive]` projection instead returns a default-valued instance, so neither nullability path detects it. Project an explicit existence flag, such as `[SetValue<ShipmentCreated>(true)] bool Exists`, with one assignment per creation event, and check `Exists`. Renumbering an enum does not establish existence. `CommandScenario` returns null for unseeded IDs; also seed a default-valued instance and assert that the decision refuses it.

Attach the refusal to the member the user chose, usually the key: `ValidationResult.Error("The ledger is empty.", [nameof(LedgerId)])` reports `ledgerId` although it checks the model.

A validator over a read model is an opt-in early-feedback hint, for forms that enable `autoServerValidate`. On every validate-only request it runs as a detached, unguarded, full up-to-date read (under read protection `On`, a replay of all the key's events) that protects nothing; validate followed by execute is two reads. Choose it only when feedback before submission is worth that cost, and repeat the rule in `Handle`, because only the `Handle` read is guarded. Let Arc construct such a validator: discovery registers it as transient. Do not add your own scoped, singleton, factory or instance registration for it; under read protection `On` such a validator is refused and the command fails. Keep one public constructor, and in its spec construct it with the read-model state it takes.

For explicitly protected validators outside `On`, use the "Validators outside On" guidance in `cratis-chronicle-protect-decision` (in `cratis/chronicle`).

## Dates and malformed input

`[property: ExplicitOffset]` on a `DateTimeOffset` or `DateTime` command property refuses a JSON instant without an offset or `Z`. It does not apply to route or query-string values. The accepted formats and how the value is stored are in the `cratis-arc-declare-command` skill's C# input-binding guidance. A refusal arrives as a validation result with reason `malformedRequest`, never `rule`, and its `members` names the camel-cased property; its message names that property too (exact text in the input-binding guidance). Prove acceptance and refusal through an HTTP request, since a validator test never runs the JSON binder.

Authorization takes precedence in the response, so a caller refused by authorization gets a denial rather than a binding error. Member paths in results are camel-cased per segment and keep array indices, such as `lines[2].quantity`; pass them through unchanged for field feedback.

## Result details

FluentValidation failures normally carry `ValidationResultReason.Rule`. Where an operation explicitly returns an Arc result, for example `ValidationResult.Error("Choose an available slot", ["slot"], state: new { retryable = true }, reason: ValidationResultReason.Rule, reasonDetail: "slotTaken")`, `Information` and `Warning` take the same arguments. Return a state-dependent refusal from `Handle` or `Provide`; keep the validator for input rules. Handle `malformedRequest`, `validatorFailed`, `dependencyUnavailable`, `frameworkFailure`, `concurrencyViolation` and `constraintViolation` separately from authored rules; retain a fallback for unknown reasons. Do not expose sensitive state or branch on message text.

- An append constraint refusal arrives as an `Error` with reason `constraintViolation` and the constraint's name in `reasonDetail`; declaring and naming constraints is in the `cratis-chronicle-constrain-append` skill, `references/csharp.md`.
- A missing required read model is reported with reason `dependencyUnavailable`. Under effective read protection `On`, a missing protected one is reported with reason `rule` instead, like an authored rule. Do not rely on the reason to recognize a missing instance: when the caller must be told, take the parameter as nullable and write the existence rule yourself.
- FluentValidation's `WithErrorCode` does not reach the caller. Use `WithState` for a machine-readable code on a validator rule, and `reasonDetail` on a `ValidationResult` you return yourself.
- `Handle()` refuses by returning a `ValidationResult` value. Do not return an array or sequence of them: each returned value is recognized on its own, so separate `ValidationResult` values in a tuple are each reported and merged, while a collection is not recognized as a refusal and may instead end up as ordinary response data or clash with another returned value. Put several input findings in the validator; a decision returns one refusal. Return types are in the `cratis-arc-declare-command` skill, `references/csharp-return.md`, "What `Handle` may return".

## Not supported in this SDK

- No model-bound command switch for disabling the graph or arbitrary per-property traversal exclusion. Use a purpose-built input type; `IgnoreConceptRules()` skips only that immediate concept validator. `[IgnoreValidation]` on an MVC action/controller restores ASP.NET Core handling; it is not a graph exclusion.
- No inline command-definition validation callback is needed or supplied on the model-bound command declaration. Put `Must` or `MustAsync` inside its discoverable validator.
- Generated clients cannot execute arbitrary predicates, conditional rules, decision reads or credit-card checks. Keep them server-side; use the validation endpoint for early feedback.
