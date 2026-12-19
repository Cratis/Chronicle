---
name: cratis-platform-deliver-slice
description: Use when implementing one accepted slice by hand in a Cratis application - a state change, state view, automation or translation - from backend through specifications and, where applicable, client and screen, or when coordinating the delivery of several accepted slices. Not for rendering the slice with Stage (use cratis-stage-render-slice), for deciding what the slice should do (use cratis-modeling-design-event-model), or for finding why a delivered slice misbehaves (use cratis-platform-diagnose-slice).
---
<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/SKILL.md -->

# Deliver a slice

## Contents

- What a slice is
- When to use this skill
- How a slice behaves at runtime
- Default path
- Capability catalog
- Automations and translations need a start-up check
- Example
- When it does not work

## What a slice is

A slice is one behaviour of the event model delivered as one vertical unit: the backend that decides or
serves it, the specifications that prove it, and any client or screen that uses it. Its type, chosen
in the model (`cratis-modeling-design-event-model` where installed), decides what you build.

| Type | At runtime | You build | Skills |
| --- | --- | --- | --- |
| State Change | Accepts or refuses a command; an acceptance appends events | Command, validation, decision, event types | `cratis-arc-declare-command`, `cratis-arc-validate-command`, `cratis-chronicle-record-event` (where installed) |
| State View | Builds a read model from events and serves it through queries | Read model, projection or reducer, queries | `cratis-chronicle-project-view`, `cratis-chronicle-reduce-state` (where installed), `cratis-arc-expose-query` |
| Automation | Reacts to a committed event with a follow-up command or an outside call | Reactor and what it triggers | `cratis-chronicle-react-to-fact` |
| Translation | Turns input from another service or system into this application's own facts | The boundary adapter and the command or events it records | `cratis-chronicle-react-to-fact`, `cratis-chronicle-publish-contract` (where installed), `cratis-arc-invoke-command` (where installed) |

A user-facing behaviour is usually a State Change plus the State View that shows its result: deliver
both as one piece of work, each in its own slice folder. A slice reaches another slice only through a
command, a query, an event or a shared concept, never through the other slice's internals, so each one
can change on its own.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## When to use this skill

- C# backend with React, first or routine slice: read `references/csharp-application-route.md` first; open other references only beyond it.
- One accepted slice, implemented by hand: follow the default path below.
- Several accepted slices: read [coordinate slices](references/coordinate-slices.md) first, then deliver each slice here.
- The slice is in an accepted Screenplay model and the project renders code with Stage:
  `cratis-stage-render-slice` (where installed).
- An expected outcome is still undecided: settle it in the model first (`cratis-modeling-design-event-model` where installed).
- A delivered slice misbehaves and the failing boundary is unknown: `cratis-platform-diagnose-slice`.

## How a slice behaves at runtime

- **Command.** The host authorizes, validates, then runs the handler. A refusal before append commits
  no returned events. Those events normally use the command key as their source. Uniqueness or concurrency
  violations reject the atomic append batch, not necessarily every write. Prefer one source and batch.
  Earlier batches can survive a later failure; verify what committed before retrying.
- **Read model.** Projections and reducers update stored read models after append. A query can return old
  state; an observable query pushes the change to the open screen when it lands. See guarantees by reader
  in [eventual consistency](references/eventual-consistency.md).
- **Reactor.** It runs after commit and can receive the same event again. Report unexpected handler
  or follow-up failures so the observer can recover, and make effects idempotent for redelivery and
  replay. Follow-up commands go through the same authorization and validation as a caller's; see Reactions
  in your language reference for which identity and roles they use and how to report a failure.
- **Client.** Where the consumer uses generated proxies, regenerate them from the SDK's inputs when
  the operation contract changes. Never edit them by hand.

## Default path

**Before you start.**

- **The contract.** Use the accepted Screenplay model (`cratis-screenplay-handoff-slice` where installed),
  or the agreed event-model outline without Screenplay. Check hand-written code against the accepted model;
  Stage is optional. Resolve undecided outcomes (e.g. empty input or who may act) with the owner before coding.
  For model-first versus code-first changes, see `cratis-platform-build-application` (where installed).
- **Studio and Direct, when used.** Studio's exported context is supplemental. Check its gaps and verify
  source documents against the accepted workspace pin and artifact revision. See
  `cratis-screenplay-handoff-slice` (where installed) and `cratis-studio-mcp-safety-guidance` (where installed).
  If Direct governs the issue, put the pin and slice address in the brief. Check the latest gate (`direct_gate_latest`), its evidence
  (`direct_evidence_list`) and any other required journey gates; report actual witnesses. Request governed work only
  when authorized; never bypass pending approval. For Direct tools and access, see `cratis-platform-build-application` (where installed).
- **The host.** Scaffold a missing application with `cratis-platform-start-application`. Confirm it reaches
  the intended event store (`cratis-chronicle-connect-application` where installed) and read-model store
  (`cratis-arc-connect-storage` where installed). Use a disposable namespace; keep trial events out of shared data.
- **Ownership.** Check what the target generates or renders. Never edit that output or duplicate an owned behaviour.

Establish the backend contract before wiring a consumer. Put the slice at `<Module>/<Feature>/<Slice>/`;
see Layout and Gates in your language reference. Generate required backend metadata or adapters before
compilation when the SDK needs them.

1. **Backend.** State Change: declare the command, its validation, the event types and the decision that
   turns an accepted command into events. Give each event type a stable identifier; once events are
   stored, evolve it with `cratis-chronicle-evolve-event` (where installed) rather than renaming it. State View: declare the
   read model, how events build it, and its queries. Automation or Translation: declare the reactor or the
   boundary adapter. **Gate:** the affected backend project builds without errors or warnings.
2. **Specifications.** Every slice type gets them (`cratis-specifications-exercise-backend`). Prove the
   accepted outcome and each refusal, including its reason and exact append outcome: no returned events
   committed on a pre-append refusal, none from a rejected atomic batch, and any earlier commits for
   separate batches. For one accepted invocation, prove the exact expected appends. For a State View,
   prove the read model after given events; for a reactor, prove what it produces for a delivered event.
   **Gate:** the slice's specifications executed and passed; zero executed specifications is not a pass.
3. **Client, if generated.** Generate from the SDK's actual inputs (`cratis-arc-generate-proxies` where installed);
   follow the order in your language reference. **Gate:** the generated commands and queries match
   the backend's names and shapes; run the SDK's drift check where available.
4. **Frontend, if present.** Submit once and show query state, not a manually inserted row. For a gesture
   that must reflect its result in the same frame, see `references/typescript-instant-feedback.md` in
   `cratis-arc-react-bind-slice`. In React, export the screen from the slice, mount it in the feature
   composition page and add a feature route only if missing. Follow `references/typescript-structure.md`
   in that skill, or the language reference for another stack. **Gate:** applicable lint and build checks
   pass, plus frontend specs when screen behaviour changed.
5. **See it work.** In the bound running application, exercise the slice once with fresh data as an
   authorized caller. Check exact appends for a State Change, fresh query results for a State View, and
   the start-up check below for a reactor. If the slice has a live screen, observe the change without
   reloading. A disabled button is not evidence of a backend refusal.
6. **Reconcile.** Compare the whole slice with its contract in both directions and name the executable
   witness of every contracted outcome; read [contract reconciliation](references/contract-reconciliation.md).

If a phase cannot be completed, stop and report the slice as partial. Never stub a successful result in
the browser to make a later phase look done.

## Capability catalog

Names are what the step is called across SDKs; your language reference gives the form, and states what
its SDK does not support.

**Slice structure**

- Slice folder — `<Module>/<Feature>/<Slice>/`, one slice per folder; the backend and the screen of the
  slice sit together or mirror the same path, as Layout in your language reference shows.
- Shared concept — an identifier or value type that several slices use lives at feature level, not inside
  one slice.
- Composition page (React) — the feature page that mounts each slice's screen; it is the only code that
  knows every slice of the feature, and the feature, not the slice, has the route. Another stack places
  screens and routes as its own language reference shows.

**Deciding (State Change)**

- Command declared on its own type — the default for every state change; the type declares its fields
  and its handler (`cratis-arc-declare-command`).
- Event source key — mark the property that identifies the entity; it selects where returned events are
  appended. Target another source explicitly only when the event belongs to another entity.
- Returned events — return the events of an acceptance from the handler; do not append them yourself
  inside the handler.
- Response value — return a value alongside the events when the caller needs it, such as a generated
  identifier.
- Server-generated value — the server allocates an identifier, code or secret for each invocation
  outside the request, and specifications pin it; a generated value used as the append target must be a
  new event source (`cratis-arc-declare-command`). C# only.
- Secret field — where the SDK writes a command's field values into the causation of the events it
  appends, mark a password, token or key not audited so it never reaches the permanent log; personal
  data is marked as PII instead (`cratis-fundamentals-name-value` where installed). Your language reference says
  whether this SDK records field values.
- Event type — a stable identifier per fact (`cratis-chronicle-record-event` where installed); a new generation when its
  shape must change (`cratis-chronicle-evolve-event` where installed).
- Input validation — declarative rules or a validator for the command's own fields
  (`cratis-arc-validate-command`).
- Rule over stored state — a decision read that stays valid until the append, for capacity, stock or
  status rules (`cratis-chronicle-protect-decision`).
- Uniqueness — a constraint when a value must be unique or something must happen once
  (`cratis-chronicle-constrain-append`).
- Authorization — roles or a policy on the command (`cratis-arc-authorize-request` where installed).
- Command operation — an outside call that must succeed before the commit and be reversed if it does not
  (`cratis-arc-declare-operation` where installed).

**Serving (State View)**

- Read model with a projection — the default way to turn events into stored state
  (`cratis-chronicle-project-view`).
- Reducer — when each step is easier to write as a fold over the previous state
  (`cratis-chronicle-reduce-state` where installed).
- Snapshot query — returns the state once (`cratis-arc-expose-query`).
- Observable query — keeps an open screen current without polling; the default for a list or detail the
  user watches (`cratis-arc-expose-query`).
- Paging and sorting — for collections that can grow without bound (`cratis-arc-page-query` where installed).

**Reacting (Automation and Translation)**

- Reactor — a handler per event type that runs after the commit (`cratis-chronicle-react-to-fact`).
- Follow-up command — hand a command to the Arc pipeline from the reactor so it is authorized and
  validated like any other; see Reactions in your language reference for how this SDK does it.
- System roles — let follow-up commands run as a system actor with named roles when they require
  authorization.
- Expected refusal — map a known refusal of a follow-up command (validation, a named constraint,
  authorization) to an outcome event, or acknowledge it, instead of failing the partition. C# only.
- Once-only — exclude a reactor from replay when its effect must not repeat on rebuild; it does not
  prevent redelivery after a failure, so the follow-up must still be idempotent.
- Translation — the translator executes the same command the screen uses, never an import-specific twin.
  The adapter records each outside message once, by the sender's message identity. C# has a keyed append
  for this; see Translation in the C# language reference. In another SDK the adapter keeps that record.
- Received facts — react to facts published by another event store through the local inbox
  (`cratis-chronicle-publish-contract` where installed).
- Outside input — a job, import or webhook that executes an existing command
  (`cratis-arc-invoke-command` where installed).

**Proving and inspecting**

- Command scenario — runs a command through the real pipeline in process and asserts the result and the
  appended events (`cratis-specifications-exercise-backend`).
- Given events and pinned read models — set up history and decision state for a scenario.
- Read-model and reactor scenarios — prove a projection, reducer or reactor in isolation.
- Screen specifications — prove what the screen decides, such as a draft surviving a refusal
  (`cratis-specifications-test-application-ui` where installed).
- Running catalog — when mapped, `/.cratis/commands` and `/.cratis/queries` list exposed operations; use `cratis arc commands list` and `cratis arc queries list` with the host's configured access.
- Event check — use `cratis chronicle events get` scoped to the store, namespace, sequence, source and test range to verify exact appends for the invocation (`cratis-chronicle-cli-operations` where installed).
- Event tail — use `cratis chronicle events tail` to read the highest used sequence position, not the number of events or proof of exactly-once delivery.
- Observer check — use `cratis chronicle observers list` and `cratis chronicle observers show` to check subscription and progress (`cratis-chronicle-inspect-observer` where installed).
- Code against model — use `cratis screenplay conform` for structural comparison (C# only); the invocation is under "Inspecting" in `references/csharp-verify.md`; see [what it does not prove](references/contract-reconciliation.md).
- Namespace against model — use `cratis screenplay conform-namespace` for observed registry, appends and subscriptions; see `cratis-chronicle-cli-operations` (where installed) for scan bounds and exit semantics.
- Namespace audit over MCP — use `audit_screenplay_conformance` with an explicit sequence and scan range; see `cratis-chronicle-mcp-inspection` (where installed) for inputs, limits and coverage.
- Executed witnesses — use specs and targeted live checks to prove outcomes; neither a clean structural comparison nor a namespace observation replaces them. No observed append is informational or unknown, not proof of missing implementation.

**Off the default path**

- Publish as an MCP tool — when an agent must call the slice's command or query
  (`cratis-arc-expose-mcp-operation` where installed); C# only.
- Cross-service proof — when the slice's fact must change what another service shows
  (`cratis-platform-verify-service-handoff` where installed).

## Automations and translations need a start-up check

A reactor specification delivers an event straight to the reactor. It proves what the reactor does and
nothing about whether the running application subscribes it. For an Automation or Translation slice, also
verify in the running application that:

- the reactor is registered at start-up and appears as an observer of the intended event store;
- it observes the intended event sequence and namespace;
- one test trigger reaches it and produces the expected durable follow-up without duplicates in that
  run. Test redelivery separately when duplicate effects matter.

Report this separately from the specifications.

## Example

Names here are illustrative; the application's own domain language replaces them.

A parking office issues permits. The State Change slice `Permits/Issuing/Issue` accepts an `IssuePermit`
command keyed by the permit and appends `PermitIssued`; a blank registration plate is refused. The State
View slice `Permits/Issuing/Active` builds `ActivePermit` rows from `PermitIssued` and serves them through
an observable `AllActivePermits` query. Delivered means: a clerk issues a permit once, the new row
appears without a reload, a fresh query returns exactly that one row with the same identity, one
`PermitIssued` is in the event log, and a specification shows the blank plate is refused with no event
appended.

## When it does not work

- A fresh query returns the right state but the open screen stays stale: `cratis-arc-diagnose-live-query` (where installed).
- You do not know which boundary fails: trace it with `cratis-platform-diagnose-slice` before changing the
  form or the projection.

Report the observed result against the accepted outcome, not a list of files.

Read [provenance](references/provenance.md) when checking attribution.
