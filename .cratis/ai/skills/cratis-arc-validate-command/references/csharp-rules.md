<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/csharp-rules.md -->
# C#: declaring server validation rules

## Contents

- Field rules
- Data annotations
- Shared rules and conditions
- Request-scoped checks

## Field rules

Use one `CommandValidator<T>` for operation-specific checks. Import `Cratis.Arc.Commands`, `Cratis.Arc.Validation` and `FluentValidation`. Names below are illustrative. The table cells are alternative suffixes for a compatible `RuleFor(x => x.Member)`; do not combine contradictory requirements.

| Requirement | Rule suffix examples |
| --- | --- |
| Presence | `.NotNull()` rejects absence; `.NotEmpty()` also rejects whitespace strings, empty collections and default values. |
| Forbid a value | `.Null()` requires absence; `.Empty()` accepts null or an empty/default value. |
| String length | `.MinimumLength(2)`, `.MaximumLength(40)`, `.Length(2, 40)` (inclusive), `.Length(6)` (exact). Add a presence rule if null is invalid. |
| Format | `.EmailAddress()`, `.Matches("^[A-Z]{2}$")`, `.CreditCard()`; syntax is not verification of an inbox or account. |
| Equality | `.Equal("AIR")`, `.NotEqual("HOLD")`. |
| Numeric bounds | `.GreaterThan(0)`, `.GreaterThanOrEqualTo(1)`, `.LessThan(100)`, `.LessThanOrEqualTo(99)`. |
| Range | `.InclusiveBetween(1, 99)` allows the endpoints; `.ExclusiveBetween(0, 100)` excludes them. |
| Decimal digits | `.PrecisionScale(7, 2, true)` allows up to five integer and two fractional digits, ignoring trailing fractional zeros. |
| Cross-field | `RuleFor(x => x.End).Must((x, end) => end > x.Start)` attaches the refusal to `end`. |

## Data annotations

For declarative metadata use `System.ComponentModel.DataAnnotations`. On positional records target the generated property, e.g. `[property: Required, StringLength(40, MinimumLength = 2)] string Destination`. Other independent property examples: `[MinLength(2)]`, `[MaxLength(40)]`, `[Range(1, 99)]`, `[RegularExpression("[A-Z]{2}")]`, `[EmailAddress]`, `[Phone]`, `[Url]`, `[CreditCard]`. A custom `ValidationAttribute` runs server-side. On a command implementing `IValidatableObject`, `Validate` runs after successful member and type attribute checks. Do not assume all server rules project: simple unconditional literal rules and recognized annotations can generate proxy metadata, not arbitrary server logic. See `cratis-arc-generate-proxies` (where installed) for extractable families.

On a model-bound command, annotations behave as follows:

- A failed annotation always reports `Error` with reason `rule`. For a warning or information result use a validator rule.
- They apply to the command's own members. For a nested input type use a `DiscoverableValidator<T>`.
- On a concept member, `[Required]`, `[Range]`, `[StringLength]`, `[MinLength]`, `[MaxLength]` and `[RegularExpression]` check the underlying value, provided Arc generated validation metadata for the command type. Without that metadata, such as for a type from an assembly that lacks it, the attribute receives the concept object and `[StringLength]` on a non-null concept throws; use a validator rule for that member.
- A nullable concept passes annotations that tolerate absence. Add `[Required]` when absence must fail.
- Use one mechanism per member: when a rule moves to the validator, remove the matching annotation. Annotations run before validators, and a blocking annotation error refuses the command before any validator runs, so the caller sees the validator's findings only after correcting the annotated members.

## Shared rules and conditions

- A `DiscoverableValidator<Parcel>` checks a `Parcel` encountered in the command graph, including collection elements. The automatic walk carries the collection path without adding an index. Where indexed feedback matters, define `RuleForEach(x => x.Parcels).ChildRules(parcel => parcel.RuleFor(p => p.Weight).GreaterThan(0))`. For a reusable explicit child validator use `RuleFor(x => x.Parcel).SetValidator(new ParcelRules())`; don't also auto-discover the same checks.
- Put a `ConceptValidator<DestinationCode>` beside the concept for global checks. In command rules select the concept itself: `RuleFor(x => x.DestinationCode).Length(3)` applies to the underlying string and reports the owner. Do not dereference a potentially absent concept. For an exception to its global rule use `RuleFor(x => x.DestinationCode).IgnoreConceptRules().MaximumLength(8)`; other members remain validated.
- For opt-in only, derive `DomesticCodeRules : ExplicitConceptValidator<DestinationCode>` and declare concept rules there. To attach it to the concept object rather than its unwrapped string, use the FluentValidation selector in the command validator constructor: `((AbstractValidator<ScheduleDelivery>)this).RuleFor(x => x.DestinationCode).SetValidator(new DomesticCodeRules())`.
- `RuleFor(x => x.Gate).NotEmpty().When(x => x.IsPickup)` and `.Unless(x => x.IsVirtual)` condition the preceding chain. Pass `ApplyConditionTo.CurrentValidator` as the second argument to condition only the last check. For shared inputs use `.WhenCommand()` or `.WhenQuery()` after a rule (same optional scope); group rules with `WhenCommand(() => { ... })` or `WhenQuery(() => { ... })`. Inside a predicate, `context.IsCommand()` and `context.IsQuery()` give the same distinction. `ShouldAccept` / `ShouldReject` always validate as a command; spec a query-only rule with an explicit context marked `SetQuery()`.
- A discovered concept or model validator does not run for a member that is null, and null collection elements are skipped. A `NotEmpty()` inside `ConceptValidator<DestinationCode>` therefore does not reject a missing `DestinationCode?`. A concept rule on the owner sees a missing concept as the default of its underlying type, so `NotNull()` catches it only when that type is a reference type such as `string`. When absence is invalid and so is the empty or default value, add `RuleFor(x => x.DestinationCode).NotEmpty()` on the owner. When the default is a valid value, such as a quantity of `0`, `NotEmpty()` would reject it too; test the concept object itself instead: `RuleFor(x => x.Quantity).Must((command, _) => command.Quantity is not null)`.
- Edge case: to report a rule against a different field name, call `.OverridePropertyName("field")` directly after `RuleFor(...)`.

## Request-scoped checks

A validator takes no constructor dependencies: it holds input rules only, so it stays cheap on every validate-only request and the proxy generator can project its built-in rules to the client. A check that needs a service, such as whether a slot is available, is a decision on state: acquire the answer in `Provide()` or ask the service in `Handle()`, and return the refusal there (see "Where each kind of check belongs" in the C# validation reference). A service outage is not evidence that a slot is taken: don't catch dependency faults and turn them into a refusal. A successful availability check alone does not reserve anything.

A rule can still use the request context that Arc supplies to the rule callback.

Use `context.GetCausedBy()` for the operation's causing identity and `context.IsSystem()` for the trusted system actor. These accessors, including `GetTenant()`, need a live Arc operation snapshot. Calling one outside Arc's command or query pipeline, such as from a validator that MVC model validation runs for a controller body type, refuses the request as unauthorized, whatever severity the caller allows. For request-provided values use `context.ValuesAs<RoutingInputs>()`, `context.Values().region`, or `context.ProvidedValues()` for the typed values container. Outside the pipeline provided values are absent.
