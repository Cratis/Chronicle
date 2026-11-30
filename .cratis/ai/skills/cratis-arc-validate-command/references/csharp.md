<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/csharp.md -->
# C#: validate an Arc command

Prerequisite: `Cratis.Arc`; validators use FluentValidation.

Add the validator beside the existing `RegisterAuthor` command in its feature slice. Arc discovers `CommandValidator<RegisterAuthor>`; no dependency injection registration is necessary. Keep the file's existing namespace declaration; add the validator class below the command. Add `using Cratis.Arc.Commands;` for the base class and `using FluentValidation;` for the rule extensions unless those namespaces are already in scope.

```csharp
public class RegisterAuthorValidator : CommandValidator<RegisterAuthor>
{
    public RegisterAuthorValidator()
    {
        RuleFor(command => command.Name).NotEmpty();
    }
}
```

The execute pipeline applies blocking validation before `Handle`. A separate `/validate` request can provide early feedback, but is not needed to enforce the rule. For a one-off wiring check, execute registration with an empty name. Expect `IsValid` and `IsSuccess` to be false, `ValidationResults` to identify the name member, and no event to be appended. With `Aster`, expect success and one registration.

Refuse with a message → request the decision model in the validator. Need the state to build the event → take it as a `Handle` parameter. An eligible Chronicle decision read guards the append only under **effective `On`**. Resolve the command first: `[Unprotected]` forces `Off`; otherwise use its read-protection declaration, then the assembly's, then `Off`. Projects importing `Cratis.Arc.Chronicle` build properties default the unset `CratisReadProtection` to `On`. Cap the resolved mode at `Cratis:Arc:ReadProtection:MaximumMode`; consult `ReadProtection:MaximumMode` only if the namespaced key is absent. In a committed-path test, advance the protected state after validation but before append. Expect a concurrency refusal and no event from the stale decision; a passing validator test alone cannot prove that guard.

For a relationship rule, take the related model as a typed validator constructor parameter (for example, `[LookUpBy(nameof(CancelReservation.ReservationId))] Reservation? reservation`, from `Cratis.Arc.Commands`). Check both existence and the relationship to the entity being changed. Nullable allows an absent instance; it doesn't turn an invalid key into a valid one. For a committed spec of this relationship rule, supply an existing reservation for a different book: the command must still be rejected.

## Avoid

- Do not throw from `Handle` for a missing field; attach the rule to that field.
- Do not register a validator per rule. Add registration-specific rules to the existing validator.
- Do not substitute a database lookup for a protected model parameter. For uniqueness across writers use an append constraint.

## Reuse a value rule

To require a nonempty value wherever `AuthorName` is itself validated, put `public class AuthorNameValidator : ConceptValidator<AuthorName> { public AuthorNameValidator() => RuleFor(name => name.Value).NotEmpty(); }` next to `AuthorName`. Import `Cratis.Arc.Validation` and `FluentValidation`. `AuthorName` contributes only supported literal, unconditional rules to generated clients; see the C# reference in `cratis-arc-generate-proxies` for the extractable families.

## Where each kind of check belongs

| Check | Place |
| --- | --- |
| Shape of the input | Rule on the field in the validator |
| Business refusal with a message | Validator that takes the decision model |
| Acquiring data | `Provide()` |
| The decision | `Handle()` |
| An answer that must still hold at append | Eligible Chronicle read model parameter with effective protection `On` |
| An invariant of the store, such as uniqueness | Append constraint |
| A fault | Exception |

A test that calls `Handle()` directly proves none of these guards; execute through the pipeline.

## Severity

A result blocks when its severity is greater than the allowed threshold, and an allowed result is removed, not returned beside success. To show a warning the first request must block it.

- Without a declared policy only `Error` blocks.
- `X-Allowed-Severity` is capped at `Warning` on model-bound HTTP endpoints, so a client cannot waive errors by sending `3`. Relaxing that takes an explicit command or host setting.
- The command or assembly can declare a blocking floor. To block confirmed warnings, add `[BlockOnValidationSeverity(ValidationResultSeverity.Warning)]` to the command. Import `Cratis.Arc.Commands.ModelBound` and `Cratis.Arc.Validation`. A caller cannot weaken this floor.
- Without an explicit command or assembly severity policy, **declared** read protection `On` supplies an `Error` floor even if the runtime protection cap is lower. With that floor, `Error` and `Unknown` block.

## Read models as validator inputs

`[ReadModel]` marks a type; it does not load it. The provider that owns the type does: Chronicle, an EF Core `ReadOnlyDbContext` or MongoDB. Work out which one before debugging a missing instance, and tell apart no instance for a valid key, no provider for the type, and an invalid key. Declare the parameter non-nullable when the rule needs the state, so absence refuses; use a nullable parameter only when the rule handles absence. A missing or removed materialized projection or reducer (including a passive reducer) returns null. A never-created `[Passive]` projection instead returns a default-valued instance, so neither nullability path detects it. Project an explicit existence flag, such as `[SetValue<AuthorRegistered>(true)] bool Exists`, with one assignment per creation event, and check `Exists`. Renumbering an enum does not establish existence. `CommandScenario` returns null for unseeded IDs; also seed a default-valued instance and assert that the decision refuses it.

For explicitly protected validators outside `On`, use the "Validators outside On" guidance in `cratis-chronicle-protect-decision` (in `cratis/chronicle`).

## Dates and malformed input

`[property: ExplicitOffset]` on a `DateTimeOffset` or `DateTime` command property refuses a JSON instant without an offset or `Z`. It does not apply to route or query-string values, and `DateOnly` has no offset to require.

Authorization takes precedence in the response, so a caller refused by authorization gets a denial rather than a binding error. Member paths in results are camel-cased per segment and keep array indices, such as `lines[2].quantity`; pass them through unchanged for field feedback.
