---
name: cratis-chronicle-project-view
description: Use when projecting events into a queryable read model (document or graph) with declarative mappings, keys, joins, children, counters or removal, or when reading, watching or replaying such a read model. Not for state that needs a custom fold (use cratis-chronicle-reduce-state) or for side effects.
compatibility: A supported application client and access to the intended kernel.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/SKILL.md -->

# Project events into a read model

## Contents

- When to use it
- How it behaves
- Default path
- Capability catalog
- Choosing off the default path
- Checks

A projection maps events to a read model. The application declares it and reads the result; the kernel runs it. A materialized projection keeps instances current in a sink; a passive one computes an instance on read, storing nothing.

## When to use it

- **Projection**: the view can be stated as "this event sets, adds to, counts into or removes that". The default for every read model.
- **Reducer** (`cratis-chronicle-reduce-state` where installed): the next state needs code over the previous state that no projection operation expresses.
- **Passive projection**: one event source's state on demand, nothing stored.
- **Graph projection**: the question traverses relationships instead of looking up a document.

A read model has one builder: a projection or a reducer.

## How it behaves

- **Asynchronous and eventually consistent.** A successful append is never proof that the stored view shows the change. To read your own change, wait for observer completion on the append result and check its outcome, or watch for the change. Waiting does not make them atomic.
- **Ordered per key, retried on failure.** Events run in order within a partition. A failing event is retried and may repeat; when retries are exhausted the partition stops until attended to and its instances lag.
- **Persisted (default).** Instances live in a sink: the document sink (MongoDB) by default, the graph sink (Neo4j) for graphs. SQL and other named sinks are set up on the kernel; a read model opts in where its SDK allows.
- **Passive.** No sink. Each read replays the stream whose event source id equals the requested key. The result reflects revisions, redactions and erasure. Never combine passive with a redirected key, a join or events from other sources: the fold can miss the creation, and a join misses joined events appended later. A passive read is not a protected command decision.
- **Input is chosen by event type.** A projection receives every event of the types its mappings name, from every event source in its one selected sequence (the event log unless the SDK infers or you pick another; see your language reference); each event lands on the instance its key selects. Tags, event source type and stream type on an append do not narrow it: use a reducer or reactor when only a subset may count. Several event types can feed one model; a property an event does not carry is left unchanged.
- **Replay rebuilds from history.** The sequence is handled again from the start; the rebuilt state is incomplete until the replay finishes. Replay does not undo effects outside the sink.
- **Replay cannot supply a fact no event carries.** A new field needs a fact history holds; otherwise record it from now on and state the gap. Never fill it with a copy job or a sink write.
- **Identity.** The projection id is a deployed identity. Keep the previous id when renaming or moving a type; a new id is a new projection.
- **Registration.** Clients with automatic registration submit definitions on connect. A full set retires omitted projections only for the same owner and registrant, leaving sink data intact; a partial set retires none. Check for per-projection failures and verify catch-up separately.
- **Version guard.** Chronicle stores each definition with the registering client's software version and compares by semantic-version precedence. A registration older than the stored one is ignored (warning logged, Workbench recommendation); an equal, missing or unparseable version replaces it: identical versions give no protection. A version change never replays. Roll back by redeploying the old code under a higher version. Only the .NET client sends a version today (see its reference); other SDKs always replace.
- **Counters see events, not transitions.** A duplicate "added" or "closed" event drifts a counter and replay reproduces the drift. Refuse the non-transition in the producing command.
- **Joins consume events, not other read models.** An unmatched join creates nothing.
- **No Chronicle form for Screenplay `update only`** (ESM v82, must not backfill): [join precedence](references/join-precedence.md#screenplay-update-only-handlers).
- **Graph writes are watermarked.** Each node and edge remembers the sequence number that last wrote it, so a redelivered event is skipped and an increment is not applied twice.

## Default path

1. Declare a persisted document model with its mapping on the model itself. Include it in the application’s projection registration or discovery.
2. Let AutoMap copy same-named event properties; add an explicit mapping only where names or sources differ.
3. Keep the default key, the event source id, unless the instance is identified by something else.
4. Name the event that creates or updates the instance, and, if instances have a deletion lifecycle, the event that removes one.
5. Read by key; expect "missing" before the first event and after removal.

## Capability catalog

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

### Declaration and projection options

| Capability | What it does / when |
|---|---|
| Model-bound | Mapping declared on the read model. Default. |
| Declarative projection (fluent builder) | A separate projection definition. Use when the model cannot carry the mapping, or for operations with no model-bound form. |
| Explicit registration | Supply the model or separate mapping when discovery does not own registration. |
| Generation delivery | Compatibility delivery is the default: events match by type regardless of generation. An active, typed projection can instead pin one generation per event type; passive and sequence-wide mappings stay on compatibility. C# SDK only. |
| Tags | Label the definition for discovery by people; labels do not filter input or trigger rebuilds. |
| Projection id | Explicit stable id; set it before a rename or move. |
| Event sequence | Read one other sequence instead of the event log (for example an inbox), by exactly the id the appends use. Sequences never merge: append every mapped event type there (the same type appended elsewhere never reaches it), or use one projection per sequence. |
| Passive | Compute on read, store nothing; event-source-id key only. |
| NotRewindable | Mark the definition as non-rewindable; this flag alone does not prevent observer replay. |
| Container name | Store under an explicit collection or table name. Changing it for an existing read model, even only its casing, makes ordinary registration reject the client's whole read-model batch. To change it on purpose, update the definition with the kernel's `UpdateDefinition` operation, then deploy matching clients; no data is moved or rebuilt. |
| Initial values | Starting defaults, captured once in the definition, not a callback per event. Every new instance starts from them, also when child events reached it first; event mappings apply on top. Prefer them to a constant set by one creating event, which misses instances other events create. They never fill a Children collection. |
| AutoMap / NoAutoMap | AutoMap is on and copies same-named properties; NoAutoMap limits a scope or one property to explicit mappings. |
| NotProjected | The property is filled by the query, not by the projection. |
| Indexes | Declare a field, nested path or ordered composite index, ascending or descending, for sink queries. Not uniqueness; that is an append constraint. |
| Event target | Publish derived state as an event rather than a document. Select a publication sequence other than the event log; the outbox requires a public target. Removal cannot retract a publication. |
| Per-stream model | Fold one declared stream of an event source on demand; supply both the source and one concrete stream id on lookup; the default stream id does not narrow, so the fold spans every stream id of that stream for the source. Nothing is stored: list screens need their own active (materialized) read model. |
| Sink | Route one read model to a named sink configured on the kernel. Moving sinks rebuilds through replay. |

### Event sources

| Operation | What it does / when |
|---|---|
| From | Create or update the instance from one event type. |
| Join | Copy values from an event of another event source, matched through a property of the read model that holds that source's id. On a root event each joined type also supplies its latest earlier event, not merged by time: one field per type ([join precedence](references/join-precedence.md)). |
| FromEvery | Apply a mapping on every event type the projection already handles (last changed, last sequence number). Can exclude child events. |
| FromAll | Subscribe to every type, including unrelated events that can create otherwise empty instances, keyed by event source id by default. Use for sequence-wide statistics. |
| FromAll with other mappings | An event with its own From mapping or a declared join applies the all-events mappings once, through that mapping and its key; an unmatched join still creates nothing. A child-only event applies them once to the parent; child events cannot be excluded (use FromEvery for that). |
| RemovedWith | Delete the instance, or one child, on an event. The key can come from an event property, so an event of another source can remove a root. Removal changes the read model only; events stay in the log. |
| RemovedWithJoin | Remove a child from every parent holding it, on an event of the child's own source. Children only: at the root it removes nothing. |

### Property operations

| Operation | What it does |
|---|---|
| Set / SetFrom | Set from an event property. |
| SetThisValue | Map the value itself instead of a member, for a scalar child. |
| SetValue | Set a constant when an event occurs. |
| Causing identity | Select the subject, name or user name of the identity that caused the event, not the event source id. |
| SetFromEventSourceId | Set from the event source id. |
| SetFromContext | Set from event context: occurred, sequence number, correlation id, causing identity. |
| SetOnce | First value wins; a cleared value can be set again. |
| Add / Subtract | Add or subtract a numeric event value. |
| Increment / Decrement / Count | Plus one, minus one, number of events. |
| Clear / ClearWith | Set a nullable property, or a nested object, back to empty on an event. |
| Dictionary entries, RemoveKey | Maintain one entry per key taken from the event, its context or the causing identity (per-category totals); remove an entry. Keys are strings; key by a stable subject, never by an email. |

### Keys

| Key | When |
|---|---|
| Event source id | Default. |
| UsingKey | The instance is identified by an event property. |
| UsingKeyFromContext | The instance is identified by an event-context value. |
| UsingConstantKey | One shared instance for all events (a global summary). |
| UsingCompositeKey | Several values together identify the instance; keep the same structure for every event. A weekly bucket pairs the ISO week with the ISO week-year, never with the calendar year; take both from the event context (`Occurred.Week`, `Occurred.WeekYear`). |
| UsingParentKey, UsingParentKeyFromContext, UsingParentCompositeKey, UsingConstantParentKey | In a child scope: which parent instance the event belongs to. Default is the event source id. |

### Children, nested objects, variants

| Capability | What it does / when |
|---|---|
| Children / ChildrenFrom | A collection of identified items inside the parent: identified-by property, child key, parent key. The child mapping owns the collection: root initialization omits it; removing its last item can leave an empty array. |
| Derived child type | When a collection declares a polymorphic base, resolve an unambiguous concrete child and persist its discriminator so it can be deserialized. |
| Child join | Match the child identity rather than specifying a root-style join property. |
| Ordering | Append (default), prepend, or sorted by one child property ascending or descending. One ordering per collection; a second one is rejected. The order is stored, not computed on read: a sorted collection is re-sorted whenever a child is inserted, and equal sort values are ordered by the identifying property ascending. Updating a child never moves it; a child whose sort value changed takes its place at the next insert. |
| FromEventProperty / AddChild | The child is a value or object already carried on the event; also collections of primitive values. |
| Nested + ClearWith | One optional object on the parent, created or updated by events and cleared by others. |
| VariantOf / EntersOn / GlobalFor | Separate read models for mutually exclusive stages of one identity. The entering event creates a variant and removes the entity from the others; other events are update-only; GlobalFor shares mappings across variants. Map an updating event with an ordinary From mapping: it becomes an update-only join on the variant key that is also resolved from stored history when the entering event creates the variant. |

### Graphs

| Capability | What it does / when |
|---|---|
| Graph name | Group node and edge mappings in the same logical graph. |
| Node identity | Upsert by the node key; select an event field when the source id is not the node key. |
| Existing-only node update | Change properties without creating a missing node. |
| Node removal | Delete by key; request detach when incident edges must be deleted too. |
| Edge type and endpoints | Name the relationship and map source and target keys. An edge can create bare endpoint nodes. |
| Edge identity | Distinguish parallel edges between the same endpoints; supply the identity consistently on removal. |
| Edge removal | Delete only the matching relationship, leaving endpoints intact. |
| Element properties | Copy event or context data, set constants, add or subtract amounts, count, increment or decrement on nodes or edges. |
| Collection expansion | At the graph contract level, apply a creation or removal mapping once per item; an empty collection emits no operations. |
| Graph sink | Route to the graph store, or an in-memory graph for tests. |
| View root and fields | Anchor a typed view at a node and map node properties into it. |
| Follow relationships | Populate related views along a named edge; specify incoming or outgoing direction when ambiguous, and map edge fields when needed. |
| Traversal query | Filter roots by node values or related values and read the list or first match. A related filter selects roots, not the subset of children returned. |

### Reading and operating

| Capability | What it does |
|---|---|
| Get by key | One instance, or missing. The read for a passive projection. |
| Fold result | Where exposed, inspect the projected event count and last handled position alongside the instance. Neither is a concurrency guard. |
| Session | Pass a session identity on a keyed read; dehydrate to release its state without deleting a stored instance. |
| Get all / bounded history | Read a collection, or limit the events folded when exploring history. Do not load an unbounded collection for a list screen. |
| Materialized page | Skip and take stored instances. For server-side predicates, ordering or search, query the backing store instead of filtering after paging. |
| Watch | Receive added, modified and removed changes, not an initial list. Wait for subscription readiness before appending if missing the first change matters. Dispose the subscription when done. |
| Observe | Receive the initial collection and subsequent collections; a client-side predicate does not reduce transfer. Observe a materialized page for a bounded window. |
| Materialized change reactor | React to differences between materialized windows rather than sink change notifications; this option does not enable persistence. |
| Release protected values | For externally queried sink records, request release for the model or batch using the model’s subject; do not treat release as authorization. |
| Decision read | When a command depends on the state, use an admitted decision read and guard the append, not a display lookup. See `cratis-chronicle-protect-decision`. |
| Snapshots | Reconstruct historical instances grouped by correlation, with the contributing events and occurrence time. |
| Wait | Wait for observer completion after an append, or for a projection to become active or reach a sequence number. |
| Replay | Rebuild from the start of the sequence; where the SDK has no call, use the CLI (`cratis-chronicle-cli-operations` where installed). A `Global` or `Both` projection cannot be replayed, fully or by partition: the kernel refuses before anything changes, and a persisted replay job ends `Failed`; do not resume it. |
| Definition evolution | Adding only event types with no history needs no replay. For changes that affect history, `definitionEvolution` defaults to `Automatic`; `PartialOnly` and `Manual` recommend rather than run a required full replay. Check Workbench recommendations and replay progress before trusting the view. |
| FastForward | Skip the unhandled backlog and discard failed partitions; repairs nothing. |
| State / failed partitions | Running state, positions and partitions stopped on failure. See `cratis-chronicle-inspect-observer` (where installed). |
| Projection declaration language | Use a textual definition for authoring in the Workbench or for inspection; it compiles to the same kernel definition. Select the projection name, document or graph target, and source. |
| Join AutoMap override | Put `automap` or `no automap` inside a join’s `with` block; omit it to inherit the enclosing scope. Keep the declaration as the source of truth: C#, Kotlin and TypeScript code generation loses the override. |
| Named document target | Bind to a named model, a named inline shape, or an anonymous inferred shape for a one-off query. |
| Multiplied contribution | In a text declaration multiply two event values, or a value and a literal, for a derived amount rather than a unit count. |
| Ad-hoc declaration query | Preview document entries without registering. At most the first 1,000 matching events; no storage or notifications. SDK declaration queries reject graphs: register the graph projection and query its sink instead. |

## Choosing off the default path

- **Fluent builder** when the read model is shared or cannot carry annotations, or the model-bound form in your SDK lacks a needed operation.
- **Key redirection** when one event source produces instances identified by something else; then the view must be persisted.
- **Join** for display data owned by another event source; keep each fact in its own property.
- **Dictionary entries** when each key needs only one value (a total, count or latest value) and the keys come from the events, e.g. per category or per user. **Children** when each item carries several fields, needs ordering or joins, or is listed as items. **Nested** for one optional object; **variants** when the shape, not just a status, changes by stage.
- **Reducer** when the mapping needs code.

## Checks

- Read by key before the first event, after creation, after removal and, where supported, after replay.
- Use at least two keys: correct values under one constant key are still wrong.
- A join needs a matching key value, not matching property names.
- Each child appears only under its intended parent, and removal takes only that child.
- Counters equal the authoritative history after replay.
- A stored view may lag; a passive read does not prove it current.

Specify projections with the read-model scenario taught by `cratis-specifications-exercise-backend`.
