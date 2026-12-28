<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/rehearsals.md -->
# Rehearsals

## Contents

- What a rehearsal is
- Declare a rehearsal
- The preset: a fourth grant level
- Settings in a rehearsal
- Who may select it
- Diagnostics
- Executable model
- Who enforces it

## What a rehearsal is

A `rehearsal` is a stage inside the production deployment. An authorized caller selects it per request. A request that selects none runs in production.

- **Configuration:** a rehearsal can give system settings their own values.
- **Availability:** a preset adds audiences and suspends parts.
- **Data:** the runtime provides an isolated event store with read models overlaying production's. The model does not describe this storage.
- **Access:** the model says who may select the rehearsal and who may override availability inside it.

A rehearsal is not a `cratis env` environment, which configures a whole deployment. Use `cratis-environments-and-secrets` for that task.

## Declare a rehearsal

Names are illustrative. This excerpt assumes a `Ledger` module containing a `Payouts` feature.

```screenplay excerpt
audience Pilot
  description "Tenants trying the new ledger"

rehearsal Dry-Run
  description "Against the bank's test system"
  grants Pilot
  suspends Ledger/Payouts

rehearsal Demo
```

- Declare `rehearsal <Name>` at the top level. The optional body holds a `description`, access lines (`available`, `authorize`, `overrides`) and any number of `grants` and `suspends` lines.
- Start the name with a letter, followed by up to 31 letters, digits or hyphens (`PLAY1214`). The runtime uses the name to select the rehearsal and its lowercase form in database names. Declare each name once, ignoring case (`PLAY1216`). `Production` and `Main` are reserved in any casing because production is the absence of a rehearsal (`PLAY1215`).
- `grants <Audience>` gives every caller in the rehearsal a declared audience (`PLAY1217`).
- `suspends <PartPath>` suspends a module, feature or slice and everything beneath it (`PLAY1218`). Start at the module and separate the names with `/`: `Module`, `Module/Feature` or `Module/Feature/Slice`, including any nested features along the path.
- Write a description for the people who switch to the rehearsal; it is shown to them when choosing it.

## The preset: a fourth grant level

The rehearsal is a fourth grant level alongside tenant, user and system. The preset adds its audiences and suspensions on top of production; it never removes a grant or resumes a part. Check selection gates with real production grants first, then apply the rehearsal preset, then any per-request overrides the caller is allowed. An operator can also grant an audience or suspend a part for just one rehearsal at runtime.

Specifications run with everything available and have no `given rehearsal` form. Prove the preset on a running host: compare a caller's server results inside and outside the rehearsal. Check a part offered by the granted audience and a part suspended by the preset; use a caller whose production grants and suspensions let the difference show.

## Settings in a rehearsal

Use `setting <name> in <Rehearsal> ...` to give a system setting a value in a declared rehearsal (`PLAY1219` for an unknown rehearsal). If there is no rehearsal value, it uses production's. See the consume-a-package reference in `cratis-screenplay-author-extension` for both setting forms.

## Who may select it

Selecting a rehearsal is gated like a command or query: availability first (is it there for you), then authorization (are you allowed).

### Syntax

```screenplay excerpt
audience Rehearsers
  description "May work in rehearsals"

audience Testers
  description "May try parts on and off in a rehearsal"

policy RehearsalUsers
  require role "Tester" or role "Developer"

rehearsal Staging
  description "Trying changes against live data"
  available for Rehearsers
  authorize RehearsalUsers
  overrides narrow for Testers
    authorize RehearsalUsers
```

| Line | Meaning |
| --- | --- |
| `available for\|when\|with ...` | The availability gate grammar, as on a module or slice. Several lines all have to hold. |
| `authorize <Policy>` | One declared policy that decides from the caller alone. At most one per rehearsal. |
| `overrides narrow\|widen for <Audiences>` | Who may override availability per request inside the rehearsal. `narrow` switches parts and audiences off only; `widen` switches them on and off. An optional nested `authorize <Policy>` adds a caller-only policy. |

### Rules

- The gates are decided against the caller's production grants (tenant, user and system, including named systems), never against the rehearsal's own preset or the audiences it grants. A rehearsal cannot make itself available.
- With one gate, that gate decides; `available` alone still requires an authenticated caller.
- With neither gate, nobody may select the rehearsal outside Development. The compiler reports this as information (`PLAY1223`).
- Without `overrides`, nobody may override availability inside the rehearsal outside Development. Suspensions a rehearsal declares are never overridable, and production always runs as declared.
- A refused caller is told which gate refused. `NotAvailable`: an operator can grant the audiences the rehearsal is available for. `Forbidden`: the application decides who satisfies its policy. Whether switching is allowed at all, and operator locks, are runtime refusals, not model content.
- A rehearsal's `authorize` and any `authorize` under `overrides` use caller-only policies because there is no command or query. Use role checks or claims matched against literals. Policies with inputs or `reads` are refused (`PLAY1222`); so are conditions that use `matches subject`, match a command or query property, or compare recorded state, even inside `not`, `and` or `or` (`PLAY1259`).

## Diagnostics

| Code | Severity | Repair |
| --- | --- | --- |
| `PLAY1213` | Error | Fix the malformed `rehearsal` declaration. An `authorize` line must name one policy, not combine policies. |
| `PLAY1214` | Error | Start the name with a letter and use up to 31 more letters, digits or hyphens. |
| `PLAY1215` | Error | Choose a name other than `Production` or `Main`, in any casing. |
| `PLAY1216` | Error | Declare the rehearsal once; names compare ignoring case. |
| `PLAY1217` | Error | Declare the audience with `audience <Name>` or fix the name on `grants`. |
| `PLAY1218` | Error | Fix `suspends` to name an existing module, feature or slice by its `/`-separated path. |
| `PLAY1219` | Error | Declare `rehearsal <Name>` or fix the name in `setting ... in`. |
| `PLAY1221` | Error | `authorize` (on the rehearsal or under `overrides`) names an undeclared policy. Declare it with `policy <Name>`. |
| `PLAY1222` | Error | A rehearsal or override policy has inputs or `reads`. Name a policy that decides from the caller alone. |
| `PLAY1223` | Information | Neither `available` nor `authorize` is declared. Add `available for <Audience>`, `authorize <Policy>` or both. |
| `PLAY1259` | Error | A rehearsal or override policy condition needs a subject, command or query data, or recorded state. Name a policy that decides from the caller alone. |

## Executable model

Rehearsals are carried from ESM v74. Access (`available`, `policy` and `overrides` with `permission`, `available` and optional `policy`) needs ESM v77. A model whose rehearsals declare no access keeps v74 and its bytes. Targets must admit the version separately.

## Who enforces it

Arc registers the rehearsals with their access and resolves each request's rehearsal, refusing a selection as `not-available` or `forbidden`. Arc binds rehearsal-scoped configuration. AuthProxy lets an authorized person select a rehearsal and passes Arc's refusal through. Chronicle keeps rehearsal events and read models apart from production's. Stage renders the declared rehearsals. The reference evaluator answers `Selectable`, `NotAvailable` or `Forbidden`.
