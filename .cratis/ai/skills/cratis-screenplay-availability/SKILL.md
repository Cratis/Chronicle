---
name: cratis-screenplay-availability
description: Use when a Screenplay part (module, feature, slice, command, query, screen or screen element) is offered only to some tenants, users or system callers, such as a commercial package, a staged rollout, a preview or an incident switch, when a gate or attached code needs a request-scoped value through `provide`, or when declaring a `rehearsal` inside production with its own preset, settings and access. Not for deciding who may act (policy and authorize, see `cratis-screenplay-model-interaction`), validating command input, or wiring a hand-written Arc host (see `cratis-arc-host-application`).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-screenplay-availability/SKILL.md -->

# Model availability and request-scoped context

## Contents

- What availability is
- How availability behaves at runtime
- Default path
- Capability catalog
- Check the model and the host
- References

## What availability is

Availability decides whether a part is offered to the caller's tenant, user or system. Authorization (`policy` and `authorize`) decides who may use an offered part. Command rules validate input. Model availability with:

- An `audience` is a named group. The model declares that it exists, never who is in it. Operators grant membership to tenants, users and the system at runtime, so nothing ships as an accidental entitlement.
- An `availability` is a named, reusable rule.
- An `available` line gates one construct.

`provide` adds a named, request-scoped value to `$context`. Gates and attached code read it.

| Need | Use |
| --- | --- |
| Offer a part to a package, rollout cohort or preview group | `audience` + `available for` |
| The offer depends on a request value (region, state of a record) | `provide` + `available when` |
| Apply one rule to several parts, or mix audiences with a condition | `availability` block + `available with` |
| Close a part while a closing audience is granted | `available for Plus and not Incident` |
| Try parts together inside production for callers who select it | `rehearsal` with `grants`/`suspends` (see [Rehearsals](references/rehearsals.md)) |
| Decide who may act (role, group, claim, ownership) | `policy` + `authorize`, never availability |
| Switch a part off now for a tenant, a user or the system | An operator suspension at runtime. The model declares nothing. |
| Tenant commercial modules that Box Office already enforces | Keep them in Box Office. Read one as a `from host` value only if a gate needs it. |
| Chronicle's event routing audience, or a token's `aud` claim | Unrelated. A token's `aud` claim is `$context.identity.claims.aud`. Neither is a Screenplay audience. |

Availability never decides who may act, and a model never names a tenant, user or member.

Names in the examples (`Plus`, `Preview`, `Incident`, `Fleet`, `Vessel`, `region`) are illustrative.

## How availability behaves at runtime

- **Per request, at the server.** The host decides each command and query request in this order: operator suspension, then every gate on the path from module to feature to slice to the construct, then `authorize`. All gates must hold, including every `available` line on each construct.
- **Distinct refusals.** A part that is not available is refused with the reason `NotAvailable`. A suspended part is refused with `Suspended`. Clients can tell both apart from an authorization denial, so they can hide an entry or explain that the capability is not in the package. A failure to decide is a retryable error, never a denial. Failures include a lookup that errors, a source that is down, code that throws and a required provided value that is absent while a gate is decided.
- **Unknown does not satisfy a gate.** An absent `optional` value gives an unknown comparison, not a match. Declare every audience a gate uses: Arc ignores grants for undeclared names, so `for` that name can never match and `not` that name can open the gate. To close a part on purpose, grant a declared closing audience such as `Incident`. Withdrawing that grant can reopen the part.
- **Merged grants.** `$context.audiences` is the union of the tenant's, the user's and the system caller's grants. No level takes precedence. A withdrawal removes the grant only at its own level. Grants change at runtime without a redeploy, and the newest operator decision wins.
- **The event flow keeps running.** Projections and observers continue while a part is closed. A reaction can `produce` into a closed slice. Reopening needs no replay. A reaction is never gated itself and runs with the tenant's and the system's audiences, never a user's. A command that it `invokes` is checked like any other request, so it can be refused. A refusal never undoes earlier commits.
- **Screen elements follow what they bind.** A screen `action` or `data` element is offered only when its bound command or query is available and the caller is authorized. Nothing needs to be written for that. Hiding an element is presentation only; the server still enforces the command or query.
- **Provided values resolve lazily, at most once per request,** using the nearest declaration of the name. Every gate in the request sees the same value. There is no cache across requests.
- **Only model-bound commands and queries are gated.** Observable queries are refused when the subscription starts. Hand-written controller actions are not gated.
- **Specifications run with everything available.** No specification form supplies audiences or suspensions, so a specification cannot prove that a gate stays closed.
- **Persona `audience` lines** tell the board, Studio and documentation which audiences a persona is in. They change nothing at runtime.

## Default path

1. Declare each audience once at the application level and give it a `description`.
2. Gate the highest construct whose whole subtree shares the offer, usually a feature or a module, with `available for`.
3. When the offer also needs a condition, or several parts share a rule, name it in an `availability` block and gate with `available with`.
4. When a `when` condition reads a value, `provide` it at the nearest level that knows the input. Provide a per-record value at the slice, from a keyed snapshot query.
5. Compile with warnings treated as errors, then export the executable model (see Check the model and the host).
6. On the running host, prove that the part opens with the grant, stays closed without it, closes when `Incident` is granted, and is refused with `NotAvailable` when an `optional` value is absent. Also prove that a failed lookup, and a required value that is absent while a gate is decided, return a retryable error.

```screenplay
audience Plus
  description "Customers on the Plus package"

audience Incident
  description "Parts switched off during an incident"

availability VesselReporting
  description "Plus customers in the Nordics, unless an incident closes it"
  for Plus and not Incident
  when $context.region == "Nordics"

module Fleet
  provide region String from "Nordics"

  feature Vessels
    available with VesselReporting
```

For a gate on the fields of one record, a grouped gate and persona audiences, read the [complete example](references/complete-example.md).

## Capability catalog

### Declarations

Write these at the application level.

- `audience <Name>` declares an audience. Its body may hold only an optional `description "<text>"`. Declare each audience once.
- `availability <Name>` declares a reusable rule. Its body holds a `description` and any number of `for`, `when` and `with` lines, and every line must hold. Use it to share a rule or to combine forms. Availabilities must not build on each other in a cycle.
- An `audience <Name>` line under a `persona` lists one audience the persona is in, one line per audience. It is authoring metadata only and is not part of the executable model.

### Gate lines

Each gate line holds one form.

- `available for <audiences>` holds when the caller's merged grants satisfy the expression. Write audience names with `and`, `or`, parentheses and `not <Audience>`.
- `available when <condition>` holds when a condition over `$context` is true.
  - Each comparison is `$context.<path> <op> <operand>`, where `<op>` is `==`, `!=`, `>`, `>=`, `<` or `<=`.
  - The operand is a text, number or Boolean literal, or another `$context` path.
  - Combine comparisons with `and`, `or` and parentheses.
  - Exporting the executable model rejects `contains` and `starts with`.
- `available with <availabilities>` holds when the named availabilities hold. Write names with `and`, `or` and parentheses. `not` is not allowed.
- **Precedence.** `not` binds tighter than `and`, and `and` binds tighter than `or`. Use parentheses whenever grouping changes who gets the offer.
- **`not`** applies to exactly one audience name, and only in a `for` line. `available for not Incident` is valid. `not (Plus)`, `not not Plus` and `with not Rollout` are errors.
- **One form per line.** `available for Plus when ...` is an error. To mix forms in one rule, use an `availability` block. Several `available` lines on one construct must all hold.

### Where a gate goes

- **Module, feature or slice:** the gate applies to everything beneath. Prefer the highest level that fits.
- **Command or query:** the gate applies at the request boundary. An Arc host gates a read model as a whole, so give every query of one read model the same gate.
- **Screen:** the rendered client hides the screen's navigation entry and refuses its route. The server enforces the screen's commands and queries.
- **Screen `action` (a plain command action, not a guarded `when ... execute` action) or screen `data` element:** the gate can only narrow what the bound part allows. The client asks with the values of the data the screen shows. Placements of the same command or query on one screen should carry the same gate.
- **Nowhere else.** Events, read models, projections, reactions and screen elements with nothing bound (sections, tables, summaries, components) take no gate.

### Provided values

- `provide <name> <Type> [optional] from <source>` is allowed at the application, module, feature or slice level. Everything beneath reads `$context.<name>`, including fields as `$context.<name>.<field>`.
- **Literal source:** `from "Nordics"`, `from 3` or `from true` gives a fixed value.
- **Expression source:** `from $context.<path>` derives the value from other `$context` values.
- **Host source:** `from host` means the host supplies a value with this name and type. The model cannot evaluate it.
- **Query source:** `from query <Query> by <expression>[, <expression>...]` reads a declared snapshot query, one `by` expression per key. Use `from query <Query>` without `by` for a zero-key snapshot. Match the query's result type and collection shape. This is a request-scoped read, not a subscription. Stage admits only a query keyed by exactly one `$context` value (see [runtime ownership](references/runtime-ownership.md)).
- **Code source:** omit `from` and place a `file "<path>"` reference or an inline code block under the line. The code receives the provide context and returns the value, or nothing when it is absent. It is opaque to the reference evaluator. A rendered host compiles code sources only in C#.
- **Groups and identity details.** A policy can test `group "<Name>"` against the caller's `groups` claim (ESM v80). An availability gate or `provide` source that reads a declared `identity` detail is `PLAY1237`; read a token claim (`$context.identity.claims.<claim>`) or use a policy instead.
- **Request keys.** The model language names a command's input `$context.command.<property>` and a query's input `$context.arguments.<parameter>`. An Arc host, which is what Stage renders, hands both to gates and providers as `arguments` and has no `command` value. For such a host, key a command's provider or gate with `$context.arguments.<property>` as well: `$context.command.<property>` is always absent there, and Stage does not flag it. Put a request-keyed provider at the slice whose command or query carries the key.
- **`optional`** marks a value that can be absent. Code then sees null and a gate sees unknown, which keeps the part closed: the request is refused with `NotAvailable` (`403`). A `produces` mapping that reads an absent value refuses the command, so no event is appended.
- **Required (no `optional`).** A required value that is absent while a gate is decided makes the decision fail, so the request gets a retryable error (`503`), not a refusal. A body that reads an absent required value outside a gate is refused with the value's name, and asking again does not help. Mark a value `optional` whenever absence is a normal answer, such as no matching row.
- **Absence or failure.** A value is absent when a key is missing, no row matches or the host did not supply it. A failure is a store outage, code that throws or a timeout. It produces a retryable, logged error, never a denial.
- **Override.** Redeclare a name at a nearer level with the same type, and the nearest declaration wins. A value declared at a slice is not visible to sibling slices. Do not provide one name twice at one level.
- **Reserved names.** The built-in names `tenant`, `identity`, `causedBy`, `causation`, `occurred`, `audiences`, `command` and `arguments` cannot be provided. Provided values must not read each other in a cycle.
- **Reading in attached code.** Command, query, rule, policy and provide bodies read provided values from their context's values by name, or as a typed object. A provide body sees only the values it reads, already resolved. A rule's context has no identity, so never route roles or claims through a provider into a rule.

### Built-in `$context` values

`tenant`, `identity` (with claims as `identity.claims.<claim>`), `causedBy`, `causation`, `occurred`, `audiences`, `command` and `arguments`. `$identity.<path>` is another spelling of `$context.identity.<path>`. An Arc host gives gates and `from $context` providers `identity.user` and `identity.isSystem` but never `command`, `causedBy`, `causation`, `occurred` or `identity.claims`; a gate that reads one of those is always undecided, so it stays closed. Test audiences with `available for`, not with a `when` condition over `$context.audiences`. A role, group or claim test belongs in a policy; an audience is not a group declaration.

### Runtime operations

These are not declared in the model.

- **Grant or withdraw an audience** for a tenant, a user or the system. An operator decides this, and the decisions are recorded as the public events `AudienceGranted` and `AudienceWithdrawn`. For one subject, level and audience, the newest decision by decision time wins, whatever order the events arrive in.
- **Suspend or resume a part** for a tenant, a user or the system, using the events `PartSuspended` and `PartResumed`.
  - A suspension covers everything beneath the part and is checked before any gate.
  - A resume ends the suspension at its own level only.
  - Never model a suspension as an audience, a flag or a command.
  - Never use `TenantSuspended` for a suspension; that event belongs to Box Office.
- **Grant every declared audience in development** with the engine's grant-all switch (see Development switch in your language reference). It is allowed only in Development, Local, Test and Testing environments, and the host refuses to start with it anywhere else. A grant for an undeclared audience never matches.
- **Ask what is unavailable.** The host's `/.cratis/availability` observable query lists refused parts with their reason, and emits again when the decision changes. Pass `part` and `arguments` to ask about one part and the data it concerns. `part` is the full name of the command or read model type; prefer letting a generated proxy supply it. An empty list means available only for a part the host knows, because an unknown or misspelled name also returns an empty list. Clients use it to hide navigation and elements.
- **Inspect or override while developing.** `GET /.cratis/availability/model` reports the declared model and the request's overrides. There is no host-wide override route: each request carries its own overrides in the `x-cratis-availability-overrides` header, accepted on a development host or inside a rehearsal that declares `overrides`.
- **MCP tools.** A closed or suspended command or query is left out of the host's MCP tool listing, which decides without invocation arguments. A call runs the gate with its own input: preserve `NotAvailable` or `Suspended` as returned. A failed decision leaves the tool listed during discovery, or produces a retryable error during a call.
- **Wire a hand-written host.** Registering the engine, its audience source and its suspension source belongs to `cratis-arc-host-application`.

### Diagnostics

- **Errors:**
  - `PLAY1130`, `PLAY1131` and `PLAY1132`: a malformed `audience`, `availability` or `available` line.
  - `PLAY1133` and `PLAY1134`: a duplicate audience or availability.
  - `PLAY1137`: a `with` cycle.
  - `PLAY1140`: an unexpected token in a gate.
  - `PLAY1141`: an unclosed parenthesis.
  - `PLAY1171`: a misplaced `not`.
  - `PLAY1119` to `PLAY1129`: a malformed, duplicate, reserved, retyped, cyclic or wrongly sourced `provide`.
- **Warnings that leave a part closed or refusable:**
  - `PLAY1135`: an unknown audience.
  - `PLAY1136`: an unknown availability.
  - `PLAY1138`: a `when` that reads a value nothing provides.
  - `PLAY1139`: an action, form or reaction that `invokes` a command that can be unavailable while the invoker is available.
  - `PLAY1172`: an element gate that is broader than its bound part.
  - `PLAY0153`: an unknown `$context` root.

Meanings and repairs are listed in [review checks](references/review-checks.md).

## Check the model and the host

- Compile the model root with warnings as errors (`screenplay <model-root> --warnaserror`), because an unknown audience is only a warning and can change the result of a gate. Then run `screenplay export <model-root>` to catch conditions that compile but cannot be exported to the executable model.
- A specification cannot prove a grant, a refusal or a suspension. Prove them on the running host. Check the server response and its reason, not only the UI, for each of these cases: with the grant, without it, with a closing audience granted, with an absent `optional` value (`NotAvailable`), with an absent required value (retryable) and with a failed lookup (retryable).
- Studio's Availability panel (**See as a caller**) previews screen actions and data for a caller and shows which policies gate which operations, including ungated operations. Set **Signed in**, comma-separated roles, screen values (`name=value` per line), and recorded state (`Vessel vesselId=v1 active=true`, one read model instance per line). Omitted state counts as not recorded. The panel supplies no claims, audiences or suspensions and skips availability gates; use it to review policy coverage, never to prove audience or suspension behavior.
- For a rendered Stage application, check the target limits for gates and provided values in [runtime ownership](references/runtime-ownership.md) before relying on a condition or a query source. Test screen gates in the rendered application, not in the live Stage Host.

## References

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Stage rendering of gates and provided values is C#-only.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

- [Runtime ownership](references/runtime-ownership.md): read it to learn who enforces what, the refusal results a host returns, how screens and elements render, how an operator suspends a part, how to inspect and override availability while developing, and why Stage refuses a gate or provided value.
- [Complete example](references/complete-example.md): read it to combine a shared availability with a provided value, write grouped gates and persona audiences, or gate on the fields of a record.
- [Rehearsals](references/rehearsals.md): declare a `rehearsal`, its preset (`grants`, `suspends`), settings and who may select it. Review PLAY1213–PLAY1223.
- [Review checks](references/review-checks.md): read it to review a model that uses `audience`, `availability`, `available` or `provide`, including the diagnostic index with repairs.
