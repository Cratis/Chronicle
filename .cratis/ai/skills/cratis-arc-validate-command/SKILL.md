---
name: cratis-arc-validate-command
description: Use when an Arc command on a .NET, Go or Elixir backend must reject invalid input, or place a business refusal in `Provide` or `Handle`. Not for a Node server (use cratis-arc-validation-typescript), a Kotlin or Java server (use cratis-arc-validation-kotlin), or uniqueness across writers (use cratis-chronicle-constrain-append).
compatibility: Requires an Arc backend with the command already declared.
---
<!-- cratis-ai-managed: skills/cratis-arc-validate-command/SKILL.md -->

# Validate a command before it runs

A command rule checks a bound command and returns findings against wire member names. Blocking findings stop execution before the handler. A validator holds input rules only (presence, format, range, cross-field input) and takes no dependencies; a rule that depends on stored state is a decision, made in `Handle`, or in `Provide` when data must first be acquired or combined. Validation is neither authorization nor a reservation of the state that was checked.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

This skill does not cover Node (TypeScript) or JVM (Kotlin, Java) servers: use `cratis-arc-validation-typescript` (where installed) or `cratis-arc-validation-kotlin` (where installed) instead, which own rule authoring and its defaults for those SDKs.

## Default path

1. Find the existing command and the field that owns the rule. For example, a delivery instruction might require a nonempty destination (names are illustrative).
2. Declare that requirement on the field using the SDK's field rule or member selector. Keep it on the server even if the generated client can repeat it. Add it to the existing command rules rather than validating inside the handler.
3. Execute through the pipeline with an invalid destination. Assert an invalid result naming the destination and no write. Execute with a valid destination and verify one write. If the rule does not fire, check discovery or registration, the selected member, exclusions and severity policy; calling the handler directly bypasses the check.

## Field rule catalog

Choose the smallest rule that expresses the requirement. Presence and format are separate: a range or pattern need not reject an absent value. The language reference identifies supported declarations and which remain server-only.

- **Not null:** require a supplied value.
- **Not empty:** reject an empty value as well as absence.
- **Minimum length:** require at least a given length.
- **Maximum length:** cap the length.
- **Length range:** enforce both inclusive length bounds.
- **Email:** check email address syntax, not deliverability.
- **Phone:** check telephone number format.
- **URL:** check address format.
- **Pattern:** accept values matching the specified expression.
- **Strict lower bound:** exclude the lower endpoint.
- **Inclusive lower bound:** allow the lower endpoint.
- **Strict upper bound:** exclude the upper endpoint.
- **Inclusive upper bound:** allow the upper endpoint.
- **Empty:** require an empty value.
- **Null:** require absence.
- **Equal:** require a particular value.
- **Not equal:** exclude a particular value.
- **Inclusive range:** allow both endpoints.
- **Exclusive range:** exclude both endpoints.
- **Credit card:** check number format, not payment authorization.
- **Digit limits:** limit integer and fractional digits.
- **Custom predicate:** use a server-only rule for cross-field input logic; built-in rules are the ones a generated client can run.

## Composition and execution catalog

- **Command validator:** attach rules to one command when no other input type shares them.
- **Model validator:** attach reusable checks to nested input types; check the wire path reported for a failing collection element; not every graph includes its index.
- **Concept validator:** enforce a value object's invariant wherever that concept is validated; findings belong to the owning field.
- **Explicit concept validator:** opt into a reusable rule only at chosen sites instead of discovering it globally.
- **Child rules:** compose a validator for a child or apply a rule to each collection element when parent-level checks would lose field attribution.
- **Command-level opt-out:** disable automatic model validation only when intentionally replacing it; separately attached checks may still run.
- **Concept exclusion:** suppress the immediate member's inherited concept rules without removing its command-specific rules.
- **Operation-specific condition:** restrict shared rules to command or query use when the same type serves both.
- **Positive / inverse conditions:** run a rule when or unless a model predicate holds; select the current check rather than the preceding chain when only one check is conditional.
- **Registered callback:** attach a validation callback to an explicit command definition when the project uses registration rather than discoverable validators.
- **Dependencies:** keep them out of the validator. Acquire services and read models in `Provide`, or take them in `Handle`; a failed dependency is not an authored business refusal.
- **Operation context:** use the enclosing operation's tenant, actor or supplied values when the rule depends on request context. Do not infer permissions from tenant selection.
- **Decision read:** when a business refusal depends on state, take the read model in `Handle` (or acquire it in `Provide`, which may refuse) and return the refusal. Check existence and ownership. Under read protection `On` the read is enrolled in the unit of work, so a concurrent append refuses the command (`cratis-chronicle-protect-decision`); a preflight lookup alone races other writers, and a decision read is never cached across requests.
- **Validator over a read model:** an opt-in early-feedback hint only. Every validate-only request runs it as a detached, unguarded, full up-to-date read that protects nothing, so choose it only for forms that call the server validate route.
- **Message:** supply actionable feedback for the failed member rather than throwing for ordinary invalid input.
- **State:** attach safe structured data when consumers need more than the message.
- **Reason / reason detail:** distinguish authored rules from malformed requests, unavailable dependencies, validator faults, framework failures, concurrency and constraint refusals. Handle unknown reasons; never branch on prose.
- **Severity:** classify findings as information, warning or error; unknown is also a wire severity. Consult the host policy rather than assuming a warning blocks everywhere.
- **Caller allowance:** where permitted, tolerate findings up to a threshold. Tolerated findings can disappear from the result; do not rely on success carrying the warnings.
- **HTTP allowance cap / opt-out:** restrict or ignore caller-requested severity when untrusted callers must not relax policy.
- **Blocking floor:** require a severity to block even if the caller offers to tolerate it; check command versus host policy precedence.
- **Validate only:** use the service's validation route for early feedback on input without handler effects. It runs no `Provide` or `Handle`; execute still checks independently and can refuse.
- **Generated client rules:** use extractable unconditional rules for immediate feedback. Never assume a client executed conditional logic, server reads or custom callbacks.
