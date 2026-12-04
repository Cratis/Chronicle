---
applyTo: "**/.cratis/ai/rules/glossary.*"
paths:
  - "**/.cratis/ai/rules/glossary.*"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/glossary.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Cratis Glossary

One precise line per load-bearing term, so the same word means the same thing everywhere. When a rule or skill uses one of these, this is the definition it intends.

## Events & streams

- **Event** — an immutable, past-tense **fact** that something happened; declared with `[EventType]` in .NET. Subject to the event store’s redaction policies.
- **Event source** — the entity or process whose changes are recorded; one event source can have multiple named streams.
- **Event source id** — the append routing identity of an event source, carried in event context. Do not duplicate it in the payload just to identify the current source. A related source ID can be part of the fact.
- **Event stream** — an ordered part of an event source’s history within an event sequence. A stream type names the part; a stream ID selects an instance of that part.
- **Event sequence** — a named, append-ordered log; `EventSequenceId` (the event **log**, **outbox**, **inbox**).
- **Event log** — the default event sequence where domain events are appended.
- **Outbox / inbox** — cross-service event sequences: a producer appends its public contract event to the outbox; a consumer observes the inbox.
- **Public event** — an event type that is part of the contract an event store exposes to other services (`.NET`: `[Public]` or `[EventStore]` on the type, or `[EventStore]` on its assembly; otherwise private). The outbox rejects private events and the event log rejects public events.
- **EventContext** — metadata traveling with an event (event source id, sequence number, occurred, causation/correlation, subject).

## Read side

- **Read model** — derived state built from events by a projection or reducer; an optional Arc `[ReadModel]` record exposes static queries, but Chronicle-only models need no query attribute.
- **Projection** — declares how events build a read model (model-bound attributes, fluent `IProjectionFor<T>`, or PDL outside application code); pure events→state, no side effects, never reads other read models.
- **Reducer** — computes next state from current state and an event. Use **cratis-chronicle-reduce-state** for the client’s default and alternatives.
- **Reactor** — observes recorded events to trigger effects such as notifications, commands or follow-up events. See `cratis-chronicle-react-to-fact` for the client’s registration and delivery conventions.
- **Observer** — a projection, reducer or reactor consuming an event sequence and maintaining subscription, replay and quarantine state.
- **Sink** — where Chronicle sends projection or reducer state: a store such as MongoDB or SQL, or an event-sequence sink that publishes the state as new events.
- **AutoMap** — Chronicle's on-by-default mapping of matching event→read-model property names; omit `.AutoMap()` unless explicitly re-enabling mapping after `.NoAutoMap()`.
- **Graph** — a named property graph that events build through a graph projection: nodes, edges and their properties. Derived state like a read model; nothing writes to it directly.
- **Node** — a graph element with a label, one unique key and primitive properties. The label is the type name.
- **Edge** — a directed, typed graph relationship from a source node to a target node, identified by type, source key and target key (plus an identifying property when several edges of one type may join the same pair).
- **Graph sink** — where a graph is persisted (Neo4j, or the in-memory graph); it applies the five idempotent graph operations, separate from the `ISink` of document read models.
- **Query** — serves derived state as a **snapshot** (one-shot) or a **live** subscription. Use `cratis-arc-expose-query` for model-bound declaration or registration in the selected SDK.

## Write side

- **Command** — a `[Command]` record expressing an imperative **intent**; its public `Handle()` produces event(s) (or a response).
- **Provide()** — acquires inputs before `Handle()`. Keep ordinary validation, including read-model existence checks, in validators. Arc also accepts `CommandResult`, `ValidationResult` (single or sequence), and `AuthorizationResult` as control results from `Provide()`; blocking results prevent `Handle()`.
- **Causation chain** — the ordered links saying how an append came about (root process → command → …), each carrying properties. A command records its **name and its property values** there, so an event says what the command was asked to do; the chain lives in the event log and is as permanent as the events.
- **Observation command** — a command whose input comes from outside the model's own decisions (webhook, poll, sweep, retry, classifier). It compares with current state and appends nothing when nothing changed; looking is not a fact.
- **Signal event** — an event appended only to make a reactor do something (`…Requested`, `…Started`, `…Skipped`). Not a domain fact; use a job, state machine or command operation. Execute a command through the pipeline from a service; for a reactor follow-up, return the command invocation instead.
- **Constraint** — `IConstraint`; an **append-time** invariant (uniqueness / concurrency) enforced at the event-store level.
- **DCB (Dynamic Consistency Boundary)** — enforces a state-dependent invariant under concurrency over explicitly enrolled event-state reads. Use **cratis-chronicle-protect-decision**; an ordinary read or validation result does not enforce it.
- **Consistency boundary** — the scope within which an invariant holds atomically (an event source, a routed stream, or the event state enrolled by an admitted protected read).
- **EventForEventSourceId** — an envelope for appending an event to an explicit event source, with routing and append metadata where needed.
- **ReactorDelivery** — a stable identity for an event delivered to a reactor partition. Use it as an idempotency key; it is not a record that the effect ran.

## Structure & types

- **Slice** — the vertical unit of one behavior (command + events + projection + read model + component + specs), created/changed/deleted together.
- **Slice types** — **State Change** (command → events), **State View** (events → read model), **Automation** (events → side effect, including a follow-up command or event — a Screenplay `produces` / `invokes`), **Translation** (data from *outside* the model's own facts → our own facts: an external system's or another service's data recorded as events we own, keeping the external fact distinct from the local one; a Screenplay `Translate` slice with `direction outbound` is the other direction, publishing our private facts as one public contract event). A reactor that turns our own event into a follow-up event or command is an Automation, not a Translation.
- **Concept** — a `ConceptAs<T>`, a strongly-typed wrapper over a primitive domain value (never raw `Guid`/`string`/`int`).
- **EventSourceId<T>** — the strongly-typed event-source identity; derive entity identities from this, not `ConceptAs<Guid>`.
- **Proxy** — the generated TypeScript command/query client, produced from C# by the configured build target; carries a `// @generated by Cratis` header and is never hand-edited.

## Compliance & multi-tenancy

- **Subject / `[Subject]`** — the natural person a piece of PII belongs to (for GDPR erasure); defaults to the `EventSourceId<T>` identity.
- **`[PII]`** — marks an inherently personal value so Chronicle can manage/erase it.
- **`[NotAudited]`** — Arc marker that omits a command value from causation audit. It is not encryption or erasure.
- **`[Encrypted]`** — Chronicle marker for encrypting protected event values at rest. It does not suppress command auditing. Prefer a secret reference over persisting credentials; use **cratis-chronicle-protect-personal-data** for storage and erasure choices.
- **`[OnceOnly]`** — suppresses reactor delivery during replay. It does not guarantee exactly-once effects or suppress catch-up and recovery deliveries.
- **Namespace / tenant** — Chronicle isolates tenants by **namespace**; each namespace has its own events, observers, and read models.

## Profiles

- **Application profile** — building an app *on* Cratis (event-sourced CQRS, vertical slices, MVVM frontend).
- **Framework profile** — contributing to a Cratis framework repo *itself* (Arc, Chronicle, Fundamentals, Components — libraries). See `framework.md`.
