---
applyTo: "**/.cratis/ai/rules/glossary.*"
paths:
  - "**/.cratis/ai/rules/glossary.*"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/glossary.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Cratis Glossary

One precise line per load-bearing term, so the same word means the same thing everywhere. When a rule or skill uses one of these, this is the definition it intends.

## Events & streams

- **Event** — an immutable, past-tense **fact** that something happened; declared with `[EventType]` in .NET. A stored payload is replaced with a marker only by an explicit redaction request: a redaction (of one event, or of an event source's events) replaces the stored payload in the target event sequence only, not in copies made earlier such as backups, exports or events already forwarded to an inbox; system event store events cannot be redacted. An explicit revision corrects content and keeps the original. Both keep the event's sequence number; a redacted event leaves a marker with the reason. A compensation is a new event linked to the one it offsets.
- **Event source** — the entity or process whose changes are recorded; one event source can have multiple named streams.
- **Event source id** — the append routing identity of an event source, carried in event context. Do not duplicate it in the payload just to identify the current source. A related source ID can be part of the fact.
- **Event stream** — an ordered part of an event source’s history within an event sequence. A stream type names the part; a stream ID selects an instance of that part.
- **Event sequence** — a named, append-ordered log; `EventSequenceId` (the event **log**, **outbox**, **inbox**).
- **Event log** — the default event sequence where domain events are appended.
- **Outbox / inbox** — cross-service event sequences: a producer appends its public contract event to the outbox; a consumer observes the inbox.
- **Public event** — an event type that is part of the contract an event store exposes to other services (`.NET`: `[Public]` or `[EventStore]` on the type, or `[EventStore]` on its assembly; otherwise private). The outbox rejects private events and the event log rejects public events.
- **EventContext** — metadata traveling with an event: event source id, sequence number, occurred, correlation id and causation chain, caused-by identity, tags, event type with the delivered generation, stream type and id, event store and namespace, and subject. Which further members exist depends on the SDK: .NET also exposes the generation the event was appended in and, only when the event is a compensation, the sequence number it compensates for; other SDKs may omit either or report them differently, so check the SDK before relying on them. Read these from the context instead of copying them into the event; `cratis-chronicle-react-to-fact` (profile `cratis/application`) (`references/csharp.md`) lists the .NET context members.
- **Integration event** — an event that crosses a system boundary. With Chronicle outbox/inbox subscriptions, outbound it is the public contract event a producer appends to its outbox, and a consumer's reactors, reducers and projections may observe that contract directly on the inbox; other outbound delivery, such as a webhook, need not go through an outbox. Inbound raw data from an outside system, recorded as received in that system's terms as an event type of its own, stays at the boundary: only the Translation slice observes it, and everything else consumes the facts we own that the translation records.

## Read side

- **Read model** — derived state built from events by a projection or reducer; an optional Arc `[ReadModel]` record exposes static queries, but Chronicle-only models need no query attribute.
- **Projection** — declares how events build a read model (model-bound attributes, fluent `IProjectionFor<T>`, or PDL outside application code); pure events→state, no side effects, never reads other read models.
- **Reducer** — computes next state from current state and an event. Use `cratis-chronicle-reduce-state` (profile `cratis/application`) for the client’s default and alternatives. A .NET reducer may declare an optional third `EventContext` argument for recorded occurrence or sequence metadata, never wall-clock time.
- **Reactor** — observes recorded events to trigger effects such as notifications, commands or follow-up events. See `cratis-chronicle-react-to-fact` (profile `cratis/application`) for the client’s registration and delivery conventions.
- **Observer** — a projection, reducer or reactor consuming an event sequence and maintaining subscription, replay and quarantine state. A projection's replay and catch-up are one globally ordered step, a new failure stops that catch-up, a full replay leaves the observer inactive, and completing it does not resume an observer from quarantine; do not generalize this ordering to reducers.
- **Sink** — where Chronicle sends projection or reducer state: a store such as MongoDB (the default document store) or an EF Core-backed SQL sink, or an event-sequence sink that publishes the state as new events.
- **To-do list** — a read model of pending work that an Automation drains: an opening event adds the item, every event that closes the work removes it, and on each pass the reactor sends one command per eligible item (for example, one whose deadline has passed), not per listed item. The list can lag, so it only nominates candidates; the command rechecks current state.
- **AutoMap** — Chronicle's on-by-default mapping of matching event→read-model property names; omit `.AutoMap()` unless explicitly re-enabling mapping after `.NoAutoMap()`.
- **Graph** — a named property graph that events build through a graph projection: nodes, edges and their properties. Derived state like a read model; nothing writes to it directly.
- **Node** — a graph element with a label, one unique key and primitive properties. The label is the type name.
- **Edge** — a directed, typed graph relationship from a source node to a target node, identified by type, source key and target key (plus an identifying property when several edges of one type may join the same pair).
- **Graph sink** — where a graph is persisted (Neo4j, or the in-memory graph); it applies the five idempotent graph operations, separate from the `ISink` of document read models.
- **Query** — serves derived state as a **snapshot** (one-shot) or a **live** subscription. Use `cratis-arc-expose-query` (profile `cratis/application`) for model-bound declaration or registration in the selected SDK.

## Write side

- **Command** — a `[Command]` record expressing an imperative **intent**; its public `Handle()` produces event(s) (or a response).
- **Provide()** — acquires inputs after authorization and validation pass, before `Handle()`. Keep input rules (presence, format, range) in dependency-free validators; state refusals, including read-model existence checks, go in `Handle()` or `Provide()`. Arc also accepts `CommandResult`, `ValidationResult` (single or sequence), and `AuthorizationResult` as control results from `Provide()`; blocking results prevent `Handle()`.
- **Causation chain** — the ordered links saying how an append came about (root process → command → …), each carrying properties. A command records its **name and its property values** there, so an event says what the command was asked to do; the chain lives in the event log and is as permanent as the events.
- **Observation command** — a command whose input comes from outside the model's own decisions (webhook, poll, sweep, retry, classifier). It compares with current state and appends nothing when nothing changed; looking is not a fact.
- **Signal event** — an event appended only to make a reactor do something (`…Requested`, `…Started`, `…Skipped`). Not a domain fact; use a job, state machine or command operation. Execute a command through the pipeline from a service; for a reactor follow-up, return the command invocation instead.
- **Constraint** — `IConstraint`; an **append-time** invariant (uniqueness / concurrency) enforced at the event-store level.
- **DCB (Dynamic Consistency Boundary)** — enforces a state-dependent invariant under concurrency over explicitly enrolled event-state reads. Use `cratis-chronicle-protect-decision` (profile `cratis/application`); an ordinary read or validation result does not enforce it. An Arc aggregate root contributes its position as captured before its events are applied, separately from enrolled reads; a projection lookup does not.
- **Consistency boundary** — the scope within which an invariant holds atomically (an event source, a routed stream, or the event state enrolled by an admitted protected read).
- **EventForEventSourceId** — an envelope for appending an event to an explicit event source, with explicit `EventStreamType` and `EventStreamId` routing, and optional `Occurred` and `Causation` overrides.
- **ReactorDelivery** — a stable identity for an event delivered to a reactor partition. `delivery.Id` is the same across retry, failed-partition recovery and replay; derive an effect-specific `IdempotencyKeyFor` and a durably recorded receipt for the effect. It is not a record that the effect ran.

## Structure & types

- **Slice** — the vertical unit of one behavior, grouping only the artifacts that behavior needs (any of command, events, projection, read model, query, component, specs; a listing slice may have a read model, query and projection but no command or new event), created/changed/deleted together. Its folder is named for the capability (`Registration`, `Listing`), not for the command type; when present, a command is named in the imperative and an event in the past tense.
- **Slice types** — **State Change** (command → events), **State View** (events → read model), **Automation** (events → side effect, including a follow-up command or event — a Screenplay `produces` / `invokes`), **Translation** (data from *outside* the model's own facts → our own facts: an external system's or another service's data recorded as events we own, keeping the external fact distinct from the local one; a Screenplay `Translate` slice with `direction outbound` is the other direction, publishing our private facts as one public contract event). A reactor that turns our own event into a follow-up event or command is an Automation, not a Translation.
- **Concept** — a named type wrapping exactly one scalar domain value (`ConceptAs<T>` in C#, TypeScript, Kotlin and Java; a defined type in Go; `use Cratis.Chronicle.Concept` in Elixir); the bare scalar on every wire and in every store.
- **Event-source identity** — the concept type that addresses one Chronicle event history (`EventSourceId<T>` in C#); only such identities use it, every other identity is a plain concept.
- **Proxy** — the generated TypeScript command/query client, produced from the backend contract by the configured build target; carries a `// @generated by Cratis` header and is never hand-edited.

## Compliance & multi-tenancy

- **Subject / `[Subject]`** — the natural person a piece of PII belongs to (for GDPR erasure); defaults to the event-source identity.
- **`[PII]`** — marks an inherently personal value so Chronicle can manage/erase it.
- **`[NotAudited]`** — Arc marker that omits a command value from causation audit. It is not encryption or erasure.
- **`[Encrypted]`** — Chronicle marker for encrypting protected event values at rest. It does not suppress command auditing. Prefer a secret reference over persisting credentials; use `cratis-chronicle-protect-personal-data` (profile `cratis/application`) for storage and erasure choices.
- **`[OnceOnly]`** — suppresses reactor delivery during replay. On a reactor class the replay never starts; on a handler method only that handler is skipped. It does not guarantee exactly-once effects or suppress catch-up and recovery deliveries. Analyzer CHR0022 warns about a handler that returns an event side effect without `[OnceOnly]`; it is not a delivery-deduplication check.
- **Namespace / tenant** — Chronicle isolates tenants by **namespace**; each namespace has its own events, observers, and read models.

## Profiles

- **Application profile** — building an app *on* Cratis (event-sourced CQRS, vertical slices, MVVM frontend).
- **Framework profile** — contributing to a Cratis framework repo *itself* (Arc, Chronicle, Fundamentals, Components — libraries). See `framework.md`.
