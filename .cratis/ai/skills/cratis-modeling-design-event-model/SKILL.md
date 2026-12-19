---
name: cratis-modeling-design-event-model
description: Use when an agreed timeline must be cut into slices with traced values, named facts, consistency guards and owner-agreed examples before delivery, or when a changed rule needs its affected slices bounded. Not for discovering disputed intent (use cratis-modeling-discover-timeline).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-modeling-design-event-model/SKILL.md -->

# Design an event model

## Contents

- How an event model works
- When to use this skill
- Default path
- Worked example
- Capability catalog
- Choose delivery and hand over

An event model describes a system as slices of behavior along a timeline: what is asked for, the facts that become true, and what anyone can then see. Each slice is one behavior, small enough to discuss with the business, specify and deliver on its own. Support-desk names are illustrative.

Code skills named below (`cratis-chronicle-*`, `cratis-platform-*`, `cratis-specifications-*`) are in profile `cratis/application`.

## How an event model works

- **Facts.** An event is an immutable, past-tense business fact appended to one event source's history. The event source ID addresses that history like a primary key and travels with the event, not in its payload. A correction is a new fact; a new shape is a new generation.
- **Decisions.** A command is a request that can be refused; it is authorized, validated and may consult decision state. Accepted, it appends zero or more facts and may return a response such as a generated ID; acceptance without an append is normal. A refusal appends nothing and returns no response.
- **Views.** A projection or reducer derives a read model from facts; a query returns it once or keeps the caller current. Views are derived, disposable and eventually consistent: they lag appends, so a view is never proof at commit time.
- **Automations.** The system reacts to a fact, a schedule or an application trigger by recording a fact or invoking a command. Delivery can repeat, so every effect must be safe to repeat.
- **Boundaries.** Events are private by default; a public event is a published contract. Translations map private facts to public contracts, and foreign contracts or outside data to local facts.
- **Time order.** A slice can use only facts that slices to its left produce.

## When to use this skill

Use for agreed actors, facts and decisions (a complete written spec counts; note gaps as assumptions) or a changed rule. Screenplay + Stage: start at Model-first. Go elsewhere when:

- intent is disputed or unclear: `cratis-modeling-discover-timeline`;
- you start from code or shipped behavior: `cratis-modeling-trace-existing-behavior` first;
- a model or implementation needs a mistake review: `cratis-modeling-review-event-model`;
- a decided model only needs a Mermaid drawing: `cratis-event-model-diagram` (profile `cratis/screenplay`).

## Default path

Read [modeling discipline](references/modeling-discipline.md) before step 1 and on feedback, a "next slice" request or a feature change.

1. **Pick one outcome and its start.** Name the actor or trigger, request, facts (if any) and visible result. Deliver the producer and its consuming view together. Done when one sentence states the outcome.
2. **Choose one slice kind** per behavior from the catalog. Capturing outside data and reacting to it are two slices.
3. **Trace every value.** Each input comes from the caller, prior state, generation or a stated rule; each fact names its history and consumers. Work each view backward from its query and key to the contributing facts and their producers. Read [review one slice](references/review-one-slice.md) when an origin, address or consumer is unclear. Done when every input has an origin and every fact a consumer or an agreed historical reason.
4. **Name the facts** by the fact rules below. A fact that always follows one decision is a production of it; for conditional follow-up, name trigger, state, condition and outcome. Done when the owner recognizes every fact as a business transition, not an intent or a field write.
5. **Decide what can race, repeat or lag.** Ask what can be refused, succeed unchanged or overlap. Pick a guard from the consistency choices for every "must never" rule. Done when each such rule names its guard, and no rule relies on a view being current.
6. **Inventory entries and refusals.** Give every command a reachable entry its caller is authorized for, list each refusal with where it is enforced and its exact message, and for a lifecycle fill a state-by-command table. Read [command inventory](references/command-inventory.md). Done when every command has an entry and refusals (or a reason for none), and no table cell is blank.
7. **Agree examples with the owner:** the rule, a concrete setup, the action and the result, plus one contrasting example changing a single value; ask the requester or their named decision owner all open questions in one batch. Done when the owner agreed them; a draft or passing specification is not agreement. Proceed provisionally only if asked, marking unaccepted results.
8. **Check for holes:** missing identifiers, specs, field origins or consumers; references to facts or histories nothing creates; screen fields its view lacks; unauthorized decision reads. Done when each is fixed or recorded as an open question.
9. **Choose delivery and hand over.**

## Worked example

Given no history at ticket T, an agent submits `OpenTicket(T, "Printer offline")`. Accepted, it records `TicketOpened(Title: "Printer offline")` on history T, and the observable `OpenTickets` query shows a new row T with that title. Contrast: **if** the owner agrees a blank title is refused, expect the agreed message and no append. Inbound, the monitor's alert key addresses a local history: the first observation records `IncidentReported`, an identical repeat succeeds without a fact, and a separate automation slice invokes `OpenTicket` and handles its refusals. Outbound, private `TicketResolved` maps to public `TicketResolutionPublished`.

## Capability catalog

"Code:" names the skill that realizes it. Blocks work code-first unless marked model-first; **code-first only** marks what a Screenplay model cannot author or execute. [Model-first](references/model-first.md) lists the remaining Screenplay and Stage limits.

### Slice kinds

- **State change** — a caller asks the system to decide. Use for requests that may record facts.
- **State view** — a person reads facts shaped for a question; changes nothing. One view per question; specialize rather than reuse.
- **Automation** — the system reacts with no screen: a fact, schedule or trigger leads to a recorded fact or an invoked command.
- **Translation, inbound** — a foreign public event or outside data becomes a private local fact, keyed by a stable outside key. Follow-up behavior goes in its own automation slice.
- **Translation, outbound** — private local facts become exactly one public contract. Commands never publish public events directly.

### Facts

- **Past-tense name, one purpose** — `TicketOpened`, not `OpenTicket` (an intent) or `TicketUpdated` (a field write). Capture the business transition and its reason when it matters.
- **Carry what was true then** — record values whose historical meaning matters (an accepted price, not today's price); derive presentation values in views.
- **No address in the payload** — the event source ID addresses the history; do not copy it into the fact.
- **Required properties** — if absence means something else happened, that is a second fact (Stage refuses optional event properties); never invent a value.
- **Collections and shapes** — a fact can carry a list or a composite of a declared shape (an order's lines).
- **Event source type, stream type, stream ID** — name a kind of source or a part of its story (a month, an onboarding) only when guards or observers need it.
- **Private, public, foreign origin** — private by default; public only when another application consumes it; an event from another application names its origin.
- **Generations** — a new shape of the same fact is a new generation with a migration; a new meaning is a new event type. A renamed type with stored facts keeps its previous identity, or handlers stop seeing them. Code-first only (Stage refuses evolved events). Code: `cratis-chronicle-evolve-event`.
- **Tags** — labels stored with each append, for filtering and grouping by consumers: fixed values, or (code-first only) values taken from the command, its logic, its result or a shared provider.
- **Data subject** — the person a fact is about; defaults to the event source. Code-first only: marking another property as the subject (a model refuses it on a fact with personal or subject-scoped secret values; make the person the event source).
- **Personal and secret values** — classify the value concept: personal data (erasable per subject) or secret (encrypted, not erasable; keyed per subject by default, or per namespace or installation); both means personal. Address people by a random ID, never personal data. Keep secrets out of read models (show a flag or mask). Code: `cratis-chronicle-protect-personal-data`.
- **Correcting history** — a business correction is a new compensating fact linked to the original. Revise a stored fact only to repair a recording mistake: it applies asynchronously, keeps the original (not erasure) and replays only replayable observers, so check the content and replay before calling it repaired. Redact only content that must go. A shape change is a generation.
- **Closing a scope** — when no more facts belong to an item or period (a settled invoice, a closed month), close its stream: later appends there are refused; reads and replay continue. Code-first only. Code: `cratis-chronicle-constrain-append`.
- **Seed data** — reference or demo facts per event source, appended on connect unless already present; not a user action or a migration. Recording, correcting and seeding code: `cratis-chronicle-record-event`.

### Decisions

- **Identifier** — the command property that addresses the history it appends to.
- **Generated value and response** — the server creates the ID (or another value) after authorization and validation. On acceptance only, the command can return one value or a record of named values; a response-only command records no facts.
- **Decision state** — the command reads a read model by key (an alias per instance when it reads several); a passive read model is replayed on demand for decisions instead of being stored.
- **Validation** — property rules, value-concept rules and conditions over command values and decision state, each with a message. Refusal appends nothing.
- **Authorization** — policies decide who may run the command or see rows, possibly from recorded state; personas name the kinds of caller.
- **Productions** — none, one fact, several facts, conditional facts (only when a condition holds) or facts on several event sources from one decision.
- **Stream routing** — a command can direct its facts to a named event source type and stream.
- **Custom body** — when values or rules cannot be stated declaratively; it fills fact values and does not replace the declared productions.
- **External system work** — an operation only documents the dependency and never executes; a system ability invoked from a reaction executes where the target admits it.

### Consistency choices

- **View that may lag** — a materialized projection. The default for anything a person reads.
- **UI that follows changes** — an observable query.
- **Unique value or once-only fact** — a constraint: a unique value across event sources (one or several properties, shared by several event types, released by a later fact, case-insensitive, custom message) or one occurrence of an event type per source. Code-first only: keeping every claimed value, scoping to a source type, stream type or stream. Code: `cratis-chronicle-constrain-append`.
- **Rule over prior state while writers race** — a decision read folds decision state from facts and guards the append: a competing matching append makes it fail with nothing written. Code-first only: a concurrency scope narrowing or widening the guard (source, source type, stream type, stream ID, event types). Code: `cratis-chronicle-protect-decision`.
- **Values that must agree on one screen** — views and instances of a view advance independently; project them into one instance, read once. After a write: `cratis-platform-deliver-slice`, `references/eventual-consistency.md`.
- **Rule across two keys** (a course's capacity and a student's limit) — one decision read per key and one atomic append with a fact on each history that changes.
- **Editing conflict** — guard with the version the person saw, not a fresh read that hides the intervening change. Code-first only.
- **Limit per period or process within one source** — read and guard only that stream (stream type plus stream ID) instead of the whole history; also how to keep a hot, long history cheap. Code-first only.
- **Rule that depends on outside data** — record the outside observation as a fact first, then decide on it.
- **Rare violation is acceptable** — append normally and let a reaction record a correcting fact.
- **Read-after-write for one case** — use a passive read model, or wait for the materialized view's observer. In the latter case require a successful wait: a timeout or failed partition means the view may not show the fact.

### Views

- **Read model** — keyed by an identifier; shaped for one query (flat rows for lists, one rich document for details, pre-aggregated counts for dashboards).
- **Projection** — declarative mappings, joins, children, counters and removal from facts. The default builder. A graph projection builds nodes and edges when the question traverses relationships. Code: `cratis-chronicle-project-view`.
- **Reducer** — a fold over the previous state when declarative mappings cannot express it; a read model has a projection or a reducer, never both. Code: `cratis-chronicle-reduce-state`.
- **Query** — one-shot (reports, lookups) or observable (worklists, shared status); takes parameters, composite lookups and equality filters.
- **Screen** — presents a read model and offers actions gated by policy; it owns no facts.
- **Placement** — show an event or read model from another slice as a linked copy, for presentation only.

### Automation

- **Triggers** — a fact, a schedule (an interval, a daily time, a weekday, a day of the month), an application trigger, or a plain description of when it should run.
- **Narrowing** — filter by event source type or stream type (not stream ID), and by conditions over the occurrence's values.
- **Decision state** — a reaction that must decide from state invokes a command that reads it and decides. Reading a view and recording a fact directly is unprotected (a model refuses it, and attached bodies cannot read views).
- **Effects** — record a fact that needs no state read, invoke a command when a decision remains (it can refuse), or ask an outside system's ability and branch on its answer, failure or declared outcome.
- **Run-as identity** — a reaction that invokes an authorization-gated command states the system identity and roles it acts with.
- **Refusal handling** — per refusal kind (validation, constraint, a named constraint, authorization, or any validation or constraint refusal): acknowledge and move on, or record a fact.
- **To-do list** — a read model of pending work the automation drains. The closing fact removes an item once projected, so the list only nominates candidates; the command rechecks current state before acting.
- **Repeated delivery** — the same fact can arrive again; the second delivery must not repeat the business effect. Code: `cratis-chronicle-react-to-fact`.
- **Background work that is not a fact** — an application trigger stores durable work outside the event log, delivered at least once; an effect receipt makes a repeat return its recorded outcome instead of appending. Not a projection input.

### Translation

- **Inbound** — capture another application's public events or outside records (a polled API, a webhook, a topic) as local facts keyed by the outside identity, in local vocabulary. Record only meaningful changes; an unchanged record succeeds without a fact.
- **Outbound** — a projection, reducer or reaction maps private facts into the one public contract, revealing only what is meant. Code: `cratis-chronicle-publish-contract`.
- **Webhook** — send observed facts to an outside HTTP endpoint that does not read the event store; delivery is at least once, so the receiver must tolerate repeats.

### Long-running behavior

- **Process over time** — Cratis has no saga, process manager or workflow building block for applications. Model a fact per step, reactions between them and a to-do list of open work. A wait (approval, answer, deadline) is an open to-do item; the approval, answer or recorded expiry is the fact that advances the process and, once projected, removes it. The list nominates candidates; each command rechecks current state before acting. Code: `cratis-chronicle-react-to-fact`.
- **Lifecycle status** — show where one item is as a status on its read model, projected from the facts. It never decides whether a command is allowed.
- **Screenplay state machines and workflows** — tooling behavior, not an application design choice: [model-first](references/model-first.md) says what a model can state and what Stage renders. Prefer the process shape above.

### Specifications

- **Given** — prior facts (on an address or stream), read model state, caller (identity, roles and claims, or persona), clock, captured record, pinned generated value, or scripted ability answer (returned fields, declared outcome or failure).
- **When** — a command with values, an appended fact, a redelivered fact to one reaction, the clock reaching an instant, an application trigger, a captured record, a query with arguments.
- **Then** — facts or no facts; read model state, absence or query rows; scalar response or record fields; refusal or denial; command and ability invocations; tags and routes. See Specification assertions in [model-first](references/model-first.md) for exact versus subset matching.
- **Case table** — one specification with typed parameters and named cases when scenarios share steps but differ in values or expected messages.
- **Lifecycle outcome** — choose the outlet each action, wait or approval takes; expect the run to complete, fail at a node or wait at one.
- **Scope** — a specification states one slice as given, when, then; stating another slice's facts is an error. Code: `cratis-specifications-exercise-backend`.

### Organization and progress

- **Modules and features** — group slices by business area and state which others each depends on.
- **Questions and notes** — record open decisions on the model rather than guessing; a question blocks only the results that rely on it.
- **Model organization** (model-first) — availability per tenant, user or system, slice status, storylines, model checks and Studio's implementation mode; see [model-first](references/model-first.md).

## Choose delivery and hand over

**Code-first by default.** Take accepted examples to `cratis-platform-deliver-slice`: declare the facts, implement the decision, project and query the view, connect the UI. No `.play` file, export or Stage is needed. Use the delivery skill's SDK references also for any code-first-only block.

**Model-first** requires `general`'s opt-in and an unfrozen model. For basics, first run `cratis screenplay guide`. Follow the [model-only route](references/model-only-route.md) for the workflow; [model-first](references/model-first.md) for constructs beyond it.

**Hand over:** slice name and kind, trigger or intent, entry and caller, addressed identity, field origins, facts and payloads, response, refusals and messages, read result or follow-up, agreed examples, dependent slices, owner and open assumptions. Acceptance records a domain decision, not permission to execute. On either path, verify the fact schema, identity and observable outcome on the authorized target, not only generated files or model results.

Read [provenance](references/provenance.md) when checking attribution.
