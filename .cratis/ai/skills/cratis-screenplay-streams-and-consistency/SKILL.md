---
name: cratis-screenplay-streams-and-consistency
description: Use when a Screenplay model must decide which identity a fact belongs to, whether a declared stream is needed, which business rules must hold under concurrent writes, lost replies and redelivery, or how an already-stored event may change (generations, stored-name pins, release baselines). Not for general slice syntax (use cratis-screenplay-declare-slice), reaction triggers (cratis-screenplay-model-automation), audience gating (cratis-screenplay-availability) or hand-written Chronicle concurrency and constraint code.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/SKILL.md -->

# Streams, consistency and event evolution

## Contents

- What this decides
- How it behaves at run time
- Default path
- Other paths
- Capability catalog
- Verify

## What this decides

- **Identity.** Every fact belongs to one event-source instance: the history of one business identity. `for <identifier>` selects it. Decisions, `unique event` and protected reads work per instance. An `eventsource` declaration names the identity kind and can declare its identifier type. References say *stream* for an instance's history unless they say *declared stream*.
- **Classification.** A declared `stream` is a named, optionally keyed partition of one source's facts, stored as stream type and stream id. It adds routing metadata that observers can filter on. It never changes which instance a fact belongs to and is not a consistency boundary.
- **Protection.** A rule holds only where the store decides it during the append: input-only rules in command validation, uniqueness in named constraints, state-dependent rules in protected reads. Anything else is stated intent.
- **Evolution.** A stored fact's shape and stored name are a contract with every reader, including replay. Change it by adding a generation, pinning the old stored name or introducing a new event, never by editing it in place.

Names are illustrative. Model authoring uses the Screenplay DSL; for host code, use the owning Chronicle skill.

## How it behaves at run time

- **One command, one append.** A command's productions commit together. One constraint violation rejects the whole command and none of its facts commit. Facts from an earlier reaction cascade stay.
- **Evaluation order.** Authorization → property rules → required reads → derive/provide → `require` → routes → generated values → productions. Routes resolve eagerly, even for skipped conditional productions. A stream id that cannot be formatted rejects the command with no facts; see [stream-id rules](references/stream-id-rules.md).
- **Constraint scope.** A constraint covers the whole event sequence of a namespace, not the declaring slice. A unique value belongs to the source that holds it, which may claim it again. A new value replaces the old one. All-null values claim nothing (on Chronicle they release the previous claim); an empty string is a value.
- **Constraint index.** The name keys the index. Renaming starts an empty index; a failed index update after append blocks governed appends until catch-up. Never put claimed values in a violation message.
- **Protected reads.** A missing instance or refused key rejects before the decision. At commit a constraint rejection wins; otherwise an intervening fact of a handled type for that read key rejects with `Conflict` (`DecisionStateChanged`), even with no productions. See [consistency and concurrency](references/consistency-and-concurrency.md).
- **Unprotected appends.** Chronicle applies optimistic concurrency to every append, narrowed by the routing metadata. It skips the first append into a scope unless the host turns on first-append checking or the append expects no matching event. A plain view read is never protection.
- **Views lag.** A query right after a command may miss its facts.
- **Observer filters** match stored source and stream names only. Stream ids are not filtered and unrouted facts never match. Command productions carry their effective route; reaction productions, captures and public publications are unrouted.
- **Reaction productions.** With root `reaction batches atomic`, one trigger occurrence's direct `produces` list is all-or-nothing. Without it, facts append one by one and an accepted prefix stays. The mode selects ESM v22. Neither mode admits stream routes on direct productions or stream-closing constraints (they fail closed), deduplicates redelivery or recovers an unknown storage outcome; see `cratis-screenplay-model-automation`.
- **Generations.** References to an event resolve to its highest generation. Readers of older stored facts need a migration between consecutive generations, which the model cannot express. Stage refuses evolved events (`STAGE-ESM-026`); hand-write the migration in the host (`cratis-chronicle-evolve-event`).

## Default path

1. **One business identity per event source.** List every writer of the history (commands, reactions, captures); `screenplay lineage` traces them. Give each identifier an identity sentence ("one course offering, from opening to retirement"); every event needs a reason to belong. Membership table and split criteria: [stream patterns](references/stream-patterns.md).
2. **Place every rule at its decision point.** Fill the invariant table in [consistency and concurrency](references/consistency-and-concurrency.md), then:
   - input-only rule → command validation or `require` over command properties;
   - "no two … share" or "at most once per …" → a named `constraint` that covers every writer's event;
   - rule over current state → root `command reads protected`, `reads <View>` and `require` over the read; the view must have the protected shape (see the catalog);
   - nothing admitted → keep the rule visible, mark it **NOT enforced** in the slice description, record the race, missing guarantee and intended mechanism in slice `documentation`, and give it an owner in `STATE.md`. Never weaken authorization, `pii` or `secret` to make a tool pass.
3. **Make destinations explicit and retries safe.** Put `for <identifier>` on each command event production that belongs to the command's source. The caller chooses the identifier before the first attempt and reuses it after a lost reply. Pair it with `unique event` for a once-only fact, or a constraint for a cross-source claim. A generated identifier is fresh per operation, not deduplication.
4. **Declare a stream only for a named consumer need**: an observer that must see a subset of a source's facts, or a period or partition the business names. Key it with a non-sensitive value.
5. **Specify each rule**: the accepted case, the collision (`then error "<message>"`), the missing state (`then error "<View> does not exist."`), the retry with the same identifier and the routes (`stream` or `no stream` on `then`). Sequential specifications cannot express a race; write race expectations down for host tests.
6. **Never edit a stored event in place.** Add a generation for a compatible shape change and a new event for a new meaning. Use a typed rename for a new display name and verify that persisted facts keep their effective stored name. Run `screenplay baseline admit` at release and gate later edits with `screenplay baseline check`.

## Other paths

- **Stored facts already exist.** Use [event evolution](references/evolution.md) and the [worked evolution example](references/evolution-example.md). The identity owner makes the change through `cratis-screenplay-edit-workspace`. A correction is a new fact.
- **Ownership or a cross-service contract is changing.** Use [boundaries](references/boundaries.md) and walk one interaction across each boundary. For separately deployed services, use [one model per service](references/multi-service-models.md). An availability gate is not a consistency boundary.
- **Tenancy, privacy or target guarantees** → [Chronicle boundaries](references/chronicle-boundaries.md). **A view needs its own key** → [read-model keys](references/read-model-keys.md); a key does not enforce uniqueness. **Stream-id literals and reserved names** → [stream-id rules](references/stream-id-rules.md).
- **A worked model** with a competing claim, a release and an unprotected rule: [streams example](references/streams-example.md).
- **The store must enforce more than the language declares**: a constraint scoped to a source type or stream, a custom concurrency scope, or a non-uniqueness store rule. Record the gap and hand-write it in the host (`cratis-chronicle-constrain-append`, `cratis-chronicle-protect-decision`).

## Capability catalog

### Event sources and declared streams

- `eventsource <Name>` — declares an identity kind application-wide; its stored name (pin or name) must be unique and must not be exactly `Default` (`PLAY0802`). Declare one for each identity whose facts are routed by name.
- `identifier <Type>` — declares a source's nonoptional scalar identifier type; use it to make routed command, production and specification destination types explicit (`PLAY0504` for a mismatched command or production).
- `stream <Name>` (repeatable inside a source) — an unkeyed declared stream. Its stored name is unique within the source and must not be exactly `All` (`PLAY0802`); `all`, `ALL` and `Default` are valid.
- `streamId <Type>` — a scalar stream key: `String`, `Uuid`, their concepts or an integer-backed concept. Bare `Int`, enums, optional values and collections are refused (`PLAY0506`).
- `streamId` block of two or more `<part> <Type>` lines — a composite key. Declaration order is the stored order. Parts are joined with `|`, and `%` and `|` are escaped.
- `description` — quoted text or fenced prose for source or stream intent.
- `id "<OldName>"` — keeps the old stored name of a source or stream during a deliberate rename; omit it on new declarations.
- `position <x> <y>` — pins a source or note on the canvas using whole-number coordinates; authoring only.
- `sticky note on eventsources` — places a free-standing authoring note with required `description` and `position`.
- `colour pink|green|blue` — distinguishes a sticky note visually.
- `size <width> <height>` — sets a sticky note's dimensions.
- Sensitive keys — a `pii` or `secret` concept cannot be a command identifier, a `for` destination, a source identifier, a stream id, a composite part or a route source (`PLAY0515`); use a non-sensitive surrogate.

### Routing facts

- `for <property>` on a production — selects one destination instance; default to the command's `identifier` property explicitly. Only inline `produces event` can infer it from the identifier declaration. A plain omission with no bound destination uses request allocation, not the identifier by itself.
- `PLAY0470` — state `for` on every event production if any explicitly targets something other than the command identifier, or if omitted `for` occurs on both inline and plain productions.
- Command `stream <Source>.<Stream>` — classifies all its productions unless overridden; never supplies `for`.
- `streamId = <value>` — maps a scalar key; use a literal or a direct required, non-generated scalar command property of the declared type for executable models.
- `streamId` block of `<part> = <value>` — maps every composite part once; declaration order determines encoding. Omit all id mappings for an unkeyed stream.
- Production `stream <Source>.<Stream>` — replaces source, stream and id for one plain, conditional or inline production. Reactions and refusal branches cannot route (`PLAY0663`); identical overrides warn (`PLAY0664`). Stage refuses an unkeyed override under a keyed command route and an override with the literal stream id `Default` (`STAGE-ESM-036`).
- Reaction or reducer `from <Source>` or `from <Source>.<Stream>` — observer filter; only `when <Event>` triggers. `PLAY0665` refuses invalid filters; `PLAY0666` warns when no known producer lands inside.
- `@stream <Type>` — forces the property reading of a line named `stream` when `PLAY0505` reports a route-or-property ambiguity.
- `stream <Source>.<Stream>` on `given` or `when append` — seeds or appends a routed fact with a typed `for` literal and literal keys if keyed.
- `stream <Source>.<Stream>` on `then` — asserts a fact's route; `for` is optional.
- `no stream` on `then` — asserts an unrouted fact; omit both route forms to ignore routing.
- Event examples — supply a literal route or `no stream`; a step can replace the whole route. Redelivery locators can select by route. See Specification routes in [stream-id rules](references/stream-id-rules.md).

### Rules the store enforces

- `constraint <Name>` — a named store rule; the name is its identity and is unique across the application (`PLAY0392`).
- `unique <property>[, <property>] on <Event>` — a value claim across sources. Repeat the line for each other event that makes the same claim. Use only properties the event declares directly.
- `unique event <Event>` — once per source. Several lines under one name make the listed events mutually exclusive until a release.
- `released by <Event>` (repeatable) — frees the claim when the event occurs on the claiming source.
- `no overlap <start> for|until … on <Event> [per <property>]`: no two event sources hold overlapping intervals; Chronicle lacks it, so the runner must serialize appends or the host refuses the model (declare-slice events and constraints).
- `ignore casing` — case-insensitive value comparison; for property rules only (`PLAY0393`).
- `message "<text>"` — exact violation message, returned as written.
- `description` — intent only; it is not a response.
- `file <Path>` — names a hand-written Chronicle constraint. The executable model refuses it (`PLAY0268`); keep it only for existing code and prefer `unique`.

### Decisions over current state

- Root `command reads protected` — declared once in the root document; imported commands inherit it (`PLAY0780`). Without it, command reads and read paths stay unprotected and non-executable (`PLAY0271`, `PLAY0268`); `PLAY0786` offers a reviewed repair that adds it when every read qualifies.
- `reads <View>` — a protected decision read keyed by the command identifier; with neither an identifier nor `by` it is refused (`PLAY0782`). A per-request `provide` value is not a protected decision read, even when sourced from a query.
- `by <property>` — looks the view up by another required, non-generated scalar input (`String` or `Uuid`, or a non-enumeration concept over one) that matches the view key's type.
- `as <alias>` — names a read; required on every instance when the command reads the same view twice (`PLAY0410`). Aliases are unique (`PLAY0411`) and differ from command property names (`PLAY0412`).
- `<View>.<property>` or `<alias>.<property>` in `require` and production mappings — single-level paths only; `PLAY0784` names an unknown path and `PLAY0785` a view name that is read twice. Not allowed in `produces when`, responses, `for`, routes or derive/provide.
- Protected view shape — a finite, non-empty set of handled events, removal handling, keyed by event-source identity. ESM v75 also admits a read of one stream (`stream <Source>.<Stream>` with `streamId`), a per-stream passive model and a view built by one unfiltered reducer: [stream and reducer reads](references/stream-and-reducer-reads.md). Joins, children, `every`/`all`, payload, composite, generated, optional or collection keys, singleton views and named sources or streams outside an admitted stream read are refused with `PLAY0781` and a reason. No optional, advisory, query-backed or unguarded read exists.
- `reads <View>` with a child `by` block of named parts — composite lookup; authoring only and refused as protected (`by-parts`).
- `passive` on a read model — a view only commands read, replayed on demand rather than materialized. A query or screen returning it is refused (`PLAY0859`).
- Command `concurrency` block (`eventSource`, `sourceType <Name>`, `streamType <Name>`, `streamId <Name>`, `events <Event>[, <Event>]`) — documents an intended Chronicle concurrency scope. It compiles, but the executable model refuses it (`PLAY0271`), and it cannot be combined with protected reads (`PLAY0783`). Use it only to describe host code.
- Root `reaction batches atomic` — makes each trigger occurrence's direct productions all-or-nothing. `screenplay init` adds it to new models (`PLAY0693` for a duplicate or conflicting declaration).
- Generated identifiers: `cratis-screenplay-model-interaction`. `when redelivered <Event> to <Reaction>`: `cratis-screenplay-model-automation`.

### Changing stored events

- `event <Name> generation <N>` — one complete shape per generation, numbered from 1 without gaps, all in the same slice. Removing a property that a mapping, assertion, projection or constraint uses fails binding (`PLAY0273`).
- Event `id "<OldName>"` — the stored type name. Every generation has the same effective name, and stored names are unique per application (`PLAY0472`). A pin equal to the name is a no-op (`PLAY0471`).
- `screenplay rename <address> <new-name> [<folder>]` — applies a typed rename; `--kind <Kind>` disambiguates. Prefer the reviewed MCP path for stored events.
- MCP `propose-rename` — previews typed reference and identity repair for events, sources, streams and composite parts. Admitted events retain their stored name; known unadmitted revisions get no new pin; without a baseline the rename pins by default unless confirmed never persisted. Check the stored name before `apply`.
- MCP `propose-property` with `newGeneration` or `eventNeverPersisted` — changes an event field. Admitted revisions accept only `newGeneration`.
- `screenplay baseline admit <folder> --release <label>` — freezes stored shapes; use `--from-esm <file>` for an earlier shipped model. Commit the sidecar.
- `screenplay baseline check <folder>` — gate for changed or missing revisions.
- `screenplay diff <before> <after>` — review contract changes for stored readers.

### Workspace tools and repairs

- MCP `read-workspace` views `event-sources` and `event-streams` — page source and stream inventories using `expectedRevision` and, on continuation, `expectedCatalogRevision`.
- `event-source-details` and `event-stream-details` — inspect a unique declaration by `authoringKey`.
- `command-routes` — inspect authored routes and overrides, not inferred routing.
- `event-source-diagnostics` — inspect physical and assembly errors before trusting an inventory.
- MCP `propose-repair` `PLAY0664` — preview removal of an identical override.
- `PLAY0470` mixed defaults — submit reviewed destination intent for every occurrence; never infer intent from the diagnostic. See [destination repairs](references/destination-repairs.md) for this and `PLAY0478`.
- `screenplay lineage <address> [<model>]` — traces writers/readers; `--direction upstream|downstream|both` selects traversal and `--format json` serves tools.
- `screenplay export <model>` — emits the executable semantic model when binding succeeds.
- `--output <file>` — writes the export to a file rather than standard output.
- `--format openapi|ui|capability-manifest` — exports an HTTP contract, UI contract or agent capability manifest instead of the executable model.
- `--scope <Module>[.<Feature>[.<Slice>]]` — selects a subset; unavailable for capability manifests.
- `--screens` — includes admitted screens in the executable model only.

## Verify

- Each identifier has a membership decision; each invariant names every writer and its enforcement or gap; changed contracts name an owner or `ASSUMED`.
- `screenplay <model-folder> --warnaserror` checks parsing and authoring binding. Compiling alone does not prove executable binding.
- `screenplay specs <model>` runs reference specifications; `--filter <specification-address>` selects one and `--format json` returns a structured report. Exit 0 passed, 1 failed, 2 invocation/read error, 3 unsupported or unbound. Report refusals; do not weaken rules.
- After the first release, `screenplay baseline check <model-folder>` passes.
- Report parsing, binding, reference specifications, target admission and running tests separately. Races, rollback across reactions and replay compatibility need tests against the target store; specifications and rendering do not prove them.
- Reconcile every rule found only in code or only in a description with the invariant table; mark a description-only promise as stated intent with an owner.

For target admission use `cratis-stage-render-slice`; for a model acceptance review use `cratis-screenplay-accept-model`.

Read [provenance](references/provenance.md) when checking attribution.
