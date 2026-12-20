---
name: cratis-arc-validation-kotlin
description: Use when validating command inputs or query arguments in an Arc JVM (Kotlin or Java) application, including checks shared with generated clients and caller-waivable warnings. Not for access decisions (use cratis-arc-authorize-request) or invariants that must hold at append (use cratis-chronicle-constrain-append).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-arc-validation-kotlin/SKILL.md -->

# Validate command inputs and query arguments

## Contents

- When to use it
- Runtime behavior
- Default: share literal member checks
- Shared rule catalog
- Constraint annotation catalog
- Server-only and policy catalog

## When to use it

Arc validates a bound command or the supplied arguments of a query before the handler or query method runs. This skill covers the JVM SDK. Three mechanisms compose, and every finding is conjoined: none overrides another.

- **Shared member rules** are literal checks on one model's members. The compiler extracts them without running application code, the server enforces them, and the generated client repeats them for immediate feedback.
- **Constraint annotations** from a Jakarta provider run on the server; a fixed subset is also projected into the generated client.
- **Imperative validators** are server-only beans for service-backed, cross-member, conditional or non-error findings.

Choose a shared rule whenever a literal per-member check expresses the requirement. Choose an imperative validator when it needs state, services, several members or a warning. Validation is neither authorization nor a reservation of the state it read.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## Runtime behavior

- **Order:** command and query validators run once, then traversal visits each model node parent before child, model rules before concept rules. Each supplied query argument is an independent root; a shared instance is visited once per root and cycles terminate.
- **Nesting:** present nested objects and supported collection elements are validated automatically, with paths such as `parcels[0].weight`. A null parent creates no node, so require the parent explicitly if its absence is invalid.
- **Graph limits for shared rules:** the graph must be concrete, final, representable and acyclic. Inherited or polymorphic models, maps containing models, computed or serialization-ignored members and untyped members are rejected at generation; keep those rules server-only.
- **Queries:** a query whose model argument carries shared rules must be request-response and explicitly prefer the RFC QUERY method (`@QueryHttpMethod(QUERY)`). The QUERY method is on by default in both the build and the host; keep it on in both, because startup rejects a mismatch. GET-preferring and observable queries with such arguments fail proxy generation rather than dropping the check. An omitted default and an explicit null create no input node. Returned rows are never inputs, and a subscription is validated when it opens, not on each emission.
- **Severity:** shared and annotation rules always produce errors. A finding blocks when its severity is above the effective threshold; findings that do not block are removed from the result, not returned. Without a caller threshold only errors block and warnings and information are dropped, unless the artifact treats warnings as errors: then warnings block and are returned even without a threshold. To show warnings for confirmation, the caller sends `Information` as its threshold (warnings then block and are returned) and resends without it once the user accepts. The same threshold applies to execution, the validation route and queries.
- **Filter order:** authorization filters run first, then the other filters in host order. Typed validators, model, concept and shared rules are evaluated together in one built-in validation filter; provider constraints and custom filters are separate filters. Commands stop at the first filter that returns any finding and apply the threshold only afterwards, so a nonblocking command warning or information finding still skips every later command filter, possibly including provider constraints, and the handler then runs. Queries apply the threshold to each filter's result before deciding to stop, so a waived query finding skips nothing. Keep a check that must never be waived ahead of anything that can emit a nonblocking command finding: put it in an authorization filter or a filter ordered before validation, or make it a shared rule or an error in a validator. See Server-only validators in your language reference.
- **Failures:** an ordinary exception in a validator becomes safe `validatorFailed` feedback at that node, never success; cancellation propagates. Every field of a finding is client-visible, so keep secrets and exception text out of it.
- **Nested commands:** a nested command that validation rejects, or that fails or is cancelled, marks its root execution rollback-only, so the root fails too even if it handled the child's result; see `cratis-arc-invoke-command`.
- **Preflight:** the validation route, and the pipeline's in-process validation, run all command filters, authorization and validation included, without entering execution scopes, preparation, the handler or response handling. Passing preflight never replaces validation at execution.
- **Libraries:** a library that ships shared validators must ship its classes, declaration and scope metadata and its service-loaded generated module together; consumers need it at both compile time and runtime.

## Default: share literal member checks

1. Declare a shared validator alongside one concrete model. Use a public final top-level declaration with one public no-argument constructor. The compiler reads the declaration without executing it: use only direct member-rule chains with literal arguments, not variables, helpers, branches or lambdas.
2. Select a direct, public, source-declared member whose accessor returns the wire value unchanged. Put child rules on the child's own model, not on a dotted path. For example, require a shipment's destination to be nonblank and at most 80 UTF-16 code units (names are illustrative).
3. Generate the artifact module and client with the Arc build tooling; see Prerequisites in your language reference. Do not register shared validators by hand, because a hand-registered shared validator without its compiler contribution fails registration.
4. As an authenticated caller, submit a blank destination through the client and through the server validation route; an unauthenticated caller is refused before validation unless the command allows anonymous access. Both should return a destination finding; validation alone must not ship anything. If a rule is absent, verify the generated module and proxy both include its declaration; see Diagnose a missing rule in your language reference.

## Shared rule catalog

- `FluentModelValidator` — declare shared member rules over one exact model type.
- `ruleFor(member)` — start a chain for one readable wire member, not a path or index.
- `notNull()` — reject null or a missing client value.
- `notEmpty()` — require a nonblank string or nonempty supported container.
- `minLength(min)` — require at least this many UTF-16 units or elements.
- `maxLength(max)` — limit UTF-16 units or elements.
- `length(min, max)` — require an inclusive length interval.
- `emailAddress()` — check a simple whitespace-free address with one at-sign and a dotted domain.
- `phone()` — allow only ASCII digits, ECMAScript whitespace and `()+-`; whitespace alone passes.
- `url()` — require an HTTP(S) prefix followed by a non-line-terminator; this does not parse a URI.
- `matches(pattern)` — search with a portable pattern; anchor both ends for a whole-value check.
- `greaterThan(n)` — require a number above the bound.
- `greaterThanOrEqual(n)` — require a number at or above the bound.
- `lessThan(n)` — require a number below the bound.
- `lessThanOrEqual(n)` — require a number at or below the bound.
- `creditCard()` — always throws: there is no shared card-number rule. Use a card-number constraint annotation or a server-only validator instead.
- `withMessage(text)` — replace the preceding rule's message; only the first `{PropertyName}` is substituted, with the member name.
- `rules` — inspect the frozen declaration; inspection, registration or evaluation prevents further mutation.
- `validate(model)` — evaluate one declaration directly on the exact model class, with member-relative paths and no pipeline; for unit checks. It throws, rather than returning a finding, for an out-of-domain number.

Presence, length, format and numeric checks are separate. Length, format and numeric checks allow null; format checks also allow empty strings. Combine with a presence check when needed.

- **Lengths:** bounds are nonnegative integer literals; strings count UTF-16 units, containers count elements.
- **Numbers:** bounds are numeric literals, not constants, arithmetic or constructed big numbers. Members may be integer, double or big-number types, not single-precision floats. Bounds and values must be finite, within ±9007199254740991, not subnormal (a nonzero magnitude below the smallest normal double) and exactly representable as a client number; a value outside that domain yields `validatorFailed` at the model, not an ordinary comparison finding.
- **Patterns (`matches`):** use printable ASCII literals, positive character classes, grouping, alternation, quantifiers, anchors and digit, word and whitespace escapes. Flags, lookaround, backreferences, negated or nested classes, Unicode escapes and a wildcard dot are rejected.
- **Contradictions:** an empty length intersection or an empty numeric interval in one declaration fails generation: reversed bounds, or equal bounds where either end is exclusive. Equal inclusive bounds pin one value. Exact duplicates run once.
- **Card numbers:** there is no shared card-number rule, because the generated client has no such check; validate card numbers on the server with a card-number annotation or a server-only validator.

## Constraint annotation catalog

Choose annotations when the model already uses provider validation. A configured Jakarta validator enforces every constraint on the server, cascading through `@Valid`; generation adds the property mappings below to the client alongside shared rules. Other constraints stay server-only, and the client approximation need not match provider semantics exactly. Do not supply groups or payload on a mapped constraint, or flags on `@Pattern` or `@Email`, because generation rejects them. A custom `message` on a mapped constraint becomes the client rule's message. Jakarta constraints are in `jakarta.validation.constraints`, Hibernate ones in `org.hibernate.validator.constraints`, and the Arc ones in `io.cratis.arc.validation`.

- `@Valid` — cascade provider validation into the member; emits no client rule.
- `@NotNull` — `notNull()`.
- `@NotBlank` — `notEmpty()`.
- `@NotEmpty` — `notEmpty()`.
- `@Size(min, max)` — `length(min, max)` when a positive min and a max are both set; otherwise `minLength(min)` for a positive min or `maxLength(max)` for a set max.
- `@Min(value)` — `greaterThanOrEqual(value)`.
- `@Max(value)` — `lessThanOrEqual(value)`.
- `@DecimalMin(value, inclusive)` — `greaterThanOrEqual(value)`, or `greaterThan(value)` when not inclusive.
- `@DecimalMax(value, inclusive)` — `lessThanOrEqual(value)`, or `lessThan(value)` when not inclusive.
- `@Positive` — `greaterThan(0)`.
- `@PositiveOrZero` — `greaterThanOrEqual(0)`.
- `@Negative` — `lessThan(0)`.
- `@NegativeOrZero` — `lessThanOrEqual(0)`.
- `@Pattern(regexp)` — `matches(regexp)`. Annotation regexes are screened separately from, and more loosely than, `matches` declarations: they must compile and must not use inline flags, `\A`, `\Z`, `\z`, `\G`, `\Q`/`\E`, `\R`, `\X`, atomic groups, class intersection or possessive quantifiers; generation rejects those.
- `@Email` — `emailAddress()`; adds `matches(regexp)` when a non-default regexp is supplied, screened like `@Pattern`.
- `@Range(min, max)` — `greaterThanOrEqual(min)` always, so an unwritten min still enforces 0; `lessThanOrEqual(max)` only when max is set.
- `@Length(min, max)` — the same mapping as `@Size`.
- `@Digits(integer, fraction)` — `matches` with an anchored pattern: an optional sign and 1 to `integer` digits, plus, when `fraction` is positive, an optional point and 1 to `fraction` digits.
- Arc `@Phone` — `phone()`.
- Arc `@Url`, Hibernate `@URL` — `url()`.
- Arc `@CreditCard`, Hibernate `@CreditCardNumber` — enforced on the server only; generation accepts it on a string member and the generated client omits it.

## Server-only and policy catalog

Imperative validators are discovered as host beans in the host's ordering; they add nothing to the generated client. See Server-only validators in your language reference.

- `CommandValidator` — validate one command type with command context before handling; choose for service-backed or cross-member decisions.
- `QueryValidator` — validate the request's arguments with query context before invocation or before a subscription opens; match one fully qualified query name, or every query with a null name. It receives the request, not the result, and can tell an omitted argument from a supplied one.
- `ModelValidator` — apply one imperative rule at every node of an exact runtime class, including a root, in commands and supplied query arguments. Return members relative to the node; an empty member list names the node itself.
- `ModelValidationContext` — read the current member path, principal, correlation ID, tenant ID and namespace, service resolver and the originating command or query context; exactly one of the two contexts is present.
- `FundamentalsConceptValidator` — enforce a value invariant on one exact concept type wherever it occurs, without cascade annotations. The default for concepts.
- `ConceptValidator` — the same for concepts that still implement Arc's own deprecated concept interface; also matches subtypes.
- `ConceptValidationExclusion(ownerType, member)` — skip concept rules only on one direct member, by name, of an exact runtime owner class. The member must be public, readable and typed as a concept; inherited members qualify, but registering a base class does not cover subclasses. Model and provider rules on that member still run.
- `@IgnoreValidation` — skip a whole member edge and its descendants before the member is read. Other aliases, separately validated roots, owner-level imperative rules and provider class constraints still run; binding and serialization are unaffected.
- `IgnoreValidationValidator.fromFactory` — wrap an application-owned Jakarta validator factory so ignored edges are respected. The host's standard validator factory is adapted automatically; a bare custom validator is not, and startup fails when it meets an ignored input.
- `ValidationResult` — a finding with message, member paths and severity (`Information`, `Warning`, `Error`), plus optional state, reason and reason detail, all client-visible. Factories `information`, `warning` and `error` name the severity; the constructor takes an explicit `ValidationResultSeverity`.
- `ValidationResultReasons` — reason values: `rule` (default), `validatorFailed`, `dependencyUnavailable`, `malformedRequest`, `concurrencyViolation`, `constraintViolation`. Treat reasons as open strings.
- `ValidationFailure` — implement on an application exception to turn it into command findings instead of an error result; supply a nonempty list of safe findings (an empty list yields an ordinary error result). Thrown by the handler, its preparation or an execution scope, every severity is kept, so even warning-only findings reject; thrown from a command filter or response handling, the threshold applies as to any finding. Commands only, not queries.
- `POST <command-route>/validate` — run command filters and checks without invoking the handler.
- `validate(command, options)` — trusted in-process preflight on the command pipeline: the same filters as the validation route, without scopes, preparation, handler or response handling. Use for a server-side check before committing to work.
- `allowedValidationSeverity` — the threshold in in-process command and query execution options. It is trusted and used as is: the host cap, `@AllowCallerValidationSeverity` and `@TreatWarningsAsErrors` are applied only by the request transports, so pass the threshold the artifact calls for. A nested command inherits its parent's.
- `X-Allowed-Severity` — request header naming the highest severity the caller accepts as nonblocking, by name or wire number (`Unknown` 0, `Information` 1, `Warning` 2, `Error` 3), on command, validation and query routes, including a subscription handshake. Findings above it block; the rest are dropped. Unrecognised values are ignored. Caller-controlled, so never rely on a waivable finding for authorization or an invariant.
- `@TreatWarningsAsErrors` — make warnings block as well as errors over HTTP and subscriptions, with or without a caller threshold; put it on a command class or its handler, or on a read model or query function. No header, opt-in or host setting relaxes it; a stricter caller threshold still applies.
- `@AllowCallerValidationSeverity(maximum)` — replace the host cap, higher or lower, for one command class or for the queries of one read model class; superclasses are consulted, interfaces are not. Use `Error` only when the artifact's error findings are advisory.
- `cratis.arc.command.maximum-caller-allowed-severity` — host cap on the caller's threshold for commands and queries, `Warning` unless set.
- `cratis.arc.command.ignore-caller-allowed-severity` — ignore the header entirely, even for opted-in artifacts.
- `CommandFilter`, `QueryFilter` — a pipeline participant that returns a result fragment for every command or query. Choose only for a policy that spans artifacts and cannot be an artifact or type rule: match the intended artifacts first and return success for the rest. Authorization filters run before ordinary filters; keep a single artifact's access decision in authorization. Order a must-hold command gate before validation (see Filter order, and Server-only validators in your language reference).
