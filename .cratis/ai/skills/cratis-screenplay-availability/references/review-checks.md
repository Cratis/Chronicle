<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/review-checks.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Review checks for availability and context values

## Contents

- Gates
- Provided values
- Diagnostic index
- Verdict wording

Run these on any model that declares `audience`, `availability`, `available` or `provide`. Report a finding
with the construct address and the change to ask for; do not edit the model in a review.

## Gates

1. **A gate no persona can satisfy.** For each `available for` (through `with`, `and` and `or`), find a persona whose
   authoring `audience` lines satisfy it. If none can, check whether the model is missing a persona membership, has a misspelling, or gates a different offer than intended. Personas are authoring only, so this is a model-quality
   check, not a runtime one.
2. **Unreferenced audiences.** An `audience` that no `available for`, `availability` `for` or persona names has no model consumer.
   Ask whether it is a leftover or a missing gate.
3. **Undeclared names.** `PLAY1135` and `PLAY1136` warn about undeclared audiences and named availabilities. C# and Elixir hosts ignore undeclared grants, so there a `for` on that name cannot match but a `not` on it can pass. Fix the declaration or its reference.
4. **Gate on the wrong level.** A gate repeated on every slice of a feature belongs on the feature. A gate that
   hides something a sibling still `invokes` triggers the cross-slice warning (`PLAY1139`); check it is intended. The static check skips `when` conditions and gates that contain `not`, so review those invocations by hand.
5. **Availability used as authorization, or the reverse.** A role, claim or ownership test in `available when`, or a
   package or rollout in a `policy`, is in the wrong mechanism.
6. **Specifications.** None may depend on a gate; specifications always run with everything available. Use a host check to prove a gate stays closed.
7. **Audience name confusion.** No gate reads `$context.identity.claims.aud` as if it were an audience, and no event
   carries Chronicle's routing audience as a field.
8. **Entitlements.** A package already enforced by Box Office modules is not also modeled as an audience unless
   the model deliberately reads a host value.
9. **`not` use.** Each `not` negates one audience name and a granted audience (such as `Incident`) is what closes the part;
   PLAY1171 is an error. A list of every other audience instead of `not` is a smell. Check that the closing audience is declared.
10. **Screen element gates.** A gate on a screen `action` or `data` only narrows the derived path of the bound part; PLAY1172 means it
    is broader. Elements with nothing bound take no gate, and a guarded `when ... execute` action takes none either. Nothing models suspension (no audience, flag or command for it).
11. **Rendered target limits.** For a Stage-rendered application, every query of one read model carries the same gate, every placement of one command or query on a screen carries the same gate, and no condition compares two `$context` values. See Provided values and Stage limits in [runtime ownership](runtime-ownership.md).

A cycle through `with` reports `PLAY1137`; break it rather than weakening a gate.

## Provided values

1. **A key or built-in the host never supplies.** The model language names a command's input `$context.command.<key>`,
   but an Arc host (what Stage renders) passes a command's input as `arguments` and has no `command` value. For such a
   host, a `provide` key or `when` that reads `$context.command.<key>` is always absent; ask for
   `$context.arguments.<key>`. Likewise `causedBy`, `causation`, `occurred` and `identity.claims` are absent from an
   Arc host's gates. Stage does not flag either case. A `produces` mapping that reads an absent value refuses the command.
2. **A rule reading identity-derived values.** `RuleContext` has no `Identity`. A `provide` derived from
   `$context.identity` or `$context.causedBy` that a rule reads smuggles roles or claims into validation. Ask for it
   to move to a `policy`, or for the reason to be stated.
3. **Reserved or overriding names.** A duplicate at one level is `PLAY1123`; a type-changing override is `PLAY1125`. Built-ins `tenant`, `identity`, `causedBy`, `causation`, `occurred`, `audiences`, `command` and `arguments` are reserved (`PLAY1124`). Check that providers do not read each other in a cycle (`PLAY1129`).
4. **Source quality.** A `query` source must be a snapshot query, not observable, with one `by` expression per key
   the query takes (no `by` for a query without a key); opaque `host`, code and `file` sources mean the reference
   evaluator cannot decide a gate that reads them. A rendered application refuses a query source without exactly one
   `$context` key, or with filters, a composite key, a performer, authorization or narrowing, and refuses a provided
   value that is a collection, a concept or a composite type.
5. **Required versus optional.** An absent `optional` value is unknown, so the gate refuses with `NotAvailable`. An
   absent required value makes a C# gate's decision fail with a retryable error (`503`; other SDKs refuse), and a body that reads it is
   refused without retry. Ask for `optional` wherever absence is a normal answer (no matching row, no host value), and
   check that host tests cover both cases.
6. **Executable claims.** A `file` or inline-code `provide` is an opaque attachment the reference evaluator never runs; do not claim a specification proved allowed or denied through it.
7. **Unprovided reads.** An `available when` reading a value nothing provides at that place (PLAY1138) stays closed.
8. **Replay or compensation for reopening.** A step that replays history or undoes commits when a part reopens is
   unnecessary. History folds and reactions keep running while a part is closed, and a refusal never undoes earlier
   commits.
9. **Handlers that read provided values.** A rendered command handler may read only its command, so a handler body
   that reads a provided value is refused (`STAGE-ESM-015`). Read the value in a gate instead, or carry it on the command.

## Diagnostic index

| Code | Meaning | Repair |
| --- | --- | --- |
| `PLAY1130`, `PLAY1131`, `PLAY1132` | Malformed `audience`, `availability` or `available` line | Use only the permitted lines and forms; give each gate a PascalCase operand. |
| `PLAY1133`, `PLAY1134` | Duplicate audience or availability | Remove or rename the repeat. |
| `PLAY1135`, `PLAY1136` | Unknown audience or availability (warning) | Declare it, or fix the spelling, especially under `not`. |
| `PLAY1137` | Availabilities build on each other through `with` in a cycle | Break the cycle; do not weaken a gate. |
| `PLAY1139` | An action, form or reaction `invokes` a command that can be unavailable while the invoker is available (warning) | Align the gates, or confirm the refusal is intended. |
| `PLAY1171` | `not` on something other than one audience name in a `for` line | Write `not <Audience>`; use a closing audience instead of negating a group or an availability. |
| `PLAY1172` | A screen `action` or `data` gate broader than its bound part (warning) | Narrow the element gate or remove it. |
| `PLAY0153` | A `$context` path with an unknown root (warning) | Provide the value, or use a built-in root. |
| `PLAY1138` | `when` reads a value nothing provides (warning) | Add a `provide` at or above that place, or remove the read. |
| `PLAY1140`, `PLAY1141` | Unexpected token, or unclosed parenthesis, in a `for` or `with` line | Use only names, `and`, `or` and balanced parentheses, plus `not` before an audience in a `for` line. |
| `PLAY1119` | Malformed `provide` | Use `provide <name> <Type> [optional] from <source>`. |
| `PLAY1120` | Invalid source | Use `query`, `host`, a literal, an expression over `$context`, a `file` or an inline block. |
| `PLAY1121`, `PLAY1122` | No source or body, or both | Give exactly one of `from <source>` or a body. |
| `PLAY1123`, `PLAY1125` | A value provided twice at one level, or an override with another type | Declare it once per level; keep the type when overriding. |
| `PLAY1124` | A built-in `$context` name is provided | Choose another name. |
| `PLAY1129` | Provided values read each other in a cycle | Break the cycle. |
| `PLAY1126` | Unknown or ambiguous query | Declare the query once. |
| `PLAY1127` | Observable query | Use a snapshot query. |
| `PLAY1128` | Incompatible type, or missing or surplus key | Match the query's result type and keys. |
| `STAGE-ESM-075` | A query source the render cannot read in process, or a code body that is not C# or does not compile | Use a snapshot query keyed by exactly one `$context` value, with no filters, performer or authorization, declared with its read model; or fix the C# body. |
| `STAGE-ESM-076` | A provided value that is a collection, a concept or a composite type | Provide a read model, `Uuid`, `String`, number or Boolean. |
| `STAGE-ESM-077` | A condition that compares two `$context` values, or a value that is not text, a number or a Boolean | Compare against a literal. |
| `STAGE-ESM-078` | Queries of one read model with different gates | Give every query of the read model the same gate. |
| `STAGE-ESM-079` | The same command or query placed on one screen with different gates | Give every placement the same gate. |
| `STAGE-ESM-015` | A command handler that reads ambient context, provided values included | Read the value in a gate instead, or carry it on the command. |

## Verdict wording

Report the checks run, each finding with severity, and what was not checked (runtime audience grants, opaque conditions).
