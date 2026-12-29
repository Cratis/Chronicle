---
name: cratis-screenplay-declare-slice
description: Use when encoding an agreed command, event, constraint, read model, projection, reducer, graph or query in a Screenplay .play model, or when you need the catalog of every construct a state-change or state-view slice can declare. Not for discovering the business story (use cratis-modeling-discover-timeline), system-initiated work (cratis-screenplay-model-automation), boundary crossings (cratis-screenplay-model-translation), screens (cratis-screenplay-model-interaction) or SDK code.
compatibility: Requires the Screenplay CLI.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/SKILL.md -->

# Declare a slice in the model

Skills named below are in profile `cratis/screenplay` (`cratis-screenplay-*`), `cratis/stage` (`cratis-stage-*`) or `cratis/application` (`cratis-platform-*`).

## What a slice is

A Screenplay model’s `.play` files declare who may ask for what, which facts are recorded and which views follow. Address a slice declaration by `Module.Feature[.SubFeature].Slice.Declaration`, never by file path. Two slice types carry state:

- `StateChange`: a command decides which events to record.
- `StateView`: a read model is derived from events and answered by queries.

Start after agreeing on the outcome and setting up the workspace (`cratis-screenplay-onboard-workspace`). For opaque bodies, use the target’s skill (Stage: `cratis-stage-render-slice`).

## Default path

Learn the syntax with `cratis screenplay guide` or this example. Use domain language: root concepts, one `StateChange` per decision, one `StateView` per question.

```play
domain Example.Parking

concept PermitId    : Uuid
concept PlateNumber : String
  validate
    not empty message "A plate is required"
    max 12
concept ZoneCode : String

module Parking
  feature Permits
    slice StateChange IssuePermit
      command IssuePermit
        id    PermitId generated identifier
        plate PlateNumber
        zone  ZoneCode
        produces PermitIssued
          for id
          plate = plate
          zone  = zone
        returns id

      event PermitIssued
        plate PlateNumber
        zone  ZoneCode

      constraint OneActivePermitPerPlate
        unique plate on PermitIssued
        released by PermitRevoked
        message "This vehicle already has an active permit"

    slice StateChange RevokePermit
      command RevokePermit
        id PermitId identifier
        produces PermitRevoked
          for id

      event PermitRevoked

    slice StateView ActivePermits
      readmodel Permit
        id    PermitId key
        plate PlateNumber
        zone  ZoneCode

      projection PermitProjection => Permit
        from PermitIssued
          id = $eventSourceId
        remove with PermitRevoked

      query ActivePermits => observable Permit[]
      query PermitById => Permit optional
        by id PermitId

      screen Permits
        data Permit[] via query ActivePermits
        action IssuePermit for screen
        action RevokePermit for item
```

- `identifier` names the event source; `for id` appends there, `generated` creates the ID, and `returns id` hands it back.
- Map every required event property explicitly in `produces` (use a clock expression for a derived date). Projections copy by name; only `id` needs a mapping here.
- The store enforces one active permit per plate; read-then-decide races.
- Dialogs: `cratis-screenplay-model-interaction`.
- Use `observable` because screen commands change the list; one-off lookups (`PermitById`) and reports stay snapshots. After-write: `cratis-platform-deliver-slice`.

## How it behaves at runtime

- **Order:** authorization, property rules, required reads, provided values, `require`, then productions and response. The first refusal wins.
- **Rejections:** a failed rule rejects at any `severity`, which only guides presentation. A protected read with no instance rejects.
- **Appending:** an accepted command’s events commit together. A constraint violation rejects without committing. With `command reads protected`, a relevant fact appended between decision and commit conflicts; a constraint rejection takes precedence.
- **Views:** projections, reducers and graph projections follow the append, are eventually consistent and rebuild on replay.
- **Verdicts:** source validation, binding, reference execution and target admission are separate; the runner cannot execute opaque behavior.

## Check it

Run `screenplay format <folder>` instead of aligning columns by hand; it only changes whitespace. From the model root, run `screenplay <folder>`; expect `0 error(s)`. Fix `PLAY0533` (no issuer) with the screen action, hook or reaction that issues it. Check read-model [field origins](references/field-origins.md). Specify outcomes with `cratis-screenplay-specify-outcome`, run `screenplay specs <folder>`, and interpret verdicts with `cratis-screenplay-accept-model`.

## Capability catalog

### Application root and structure

[Structure and imports](references/structure-and-imports.md) covers file composition, placement, text and code bodies.

- `domain <Qualified.Name>`: names the application; root document, first.
- `numbers exact`: exact decimals; first line of its file; authoring-only.
- `command reads protected`: opts commands into protected `reads`; omitted `by` uses the command identifier. Whenever a command decides from state.
- `reaction batches atomic`: one trigger occurrence's direct productions commit together; invoked commands stay separate.
- `time zone "<IANA id>"` / `time zone configurable default "<IANA id>"`: zone for `today`/`now`; `configurable` lets the host override it.
- `import "<pattern>"`: loads `.play` files relative to the importer (`*`, `**`, `?`, `..`); inside a `module`/`feature` it places them there.
- `import <Qualified.Name> [from "<origin>"]`: names another application's contract, loads no file.
- `module <Name>` / `feature <Name>` (features nest): address segments; take `description`, `documentation`, `purpose`, `provide`, `available`, `authorize`, `depends on`.
- `slice <StateChange|StateView|Automation|Translate> <Name>`: one behavior unit.
- `depends on <Module[.Feature]>`: metadata. `shows event|readmodel <Path>`: draws another slice's declaration here; never redeclare it.
- `seed ["<name>"]` with `for "<event source id>"` groups: starting facts outside the executable model. `example <Name> : <Command|Event>`: a named value for specifications and screens.
- Root only: `concept`, `type`, `policy`, `audience`, `availability`, `rehearsal`, `purpose`, `persona`, `sink`, `eventsource`, `system`, `secret`, `trigger`, `statemachine`, `workflow`, `seed`.
- Text: `description "<text>"` or a fenced block, `documentation` with a `markdown` fence; text enforces nothing.
- `file <repository-relative path>` or a tagged fence: attach code; `file` on a pure declaration only navigates. `implementation` with `hint "<text>"` records intent.
- `@<name>`: escapes a keyword as a property name.

### Concepts, types and generated values

See [concepts and generated values](references/concepts-and-generated-values.md) for value rules, generators and compliance.

- `concept <Name> : <Bool|Date|DateTime|Decimal|Int|String|Time|Uuid>`: the default for every identity and meaningful value.
- `concept <Name> : Enum` with `<member> = <number>` lines: a closed set.
- `validate` on a concept: rules wherever the value appears, query parameters included.
- `validate checksum luhn|mod11|mod97`: a check digit.
- `type <Name>` with property lines: a composite shape.
- `<Type>[]` collection, then `optional` for an absent value: `tags String[] optional`.
- `generate <strategy>`: how a `generated` value is made; a `Uuid` concept needs no line. `uuid`, `uuidv7`, `ulid`, `typeid "<prefix>"`, `nanoid [<size>]`, `bytes <count> base64url|hex|base32`, `pattern "<pattern>"`, `random <min>..<max>` (an `Int`, never an identifier), `rule <Name>` with one body.
- Modifiers on the `generate` line: `prefix "<text>"`, `case lower|upper`, `alphabet "<chars>"`, `checksum luhn|mod11|mod97`.
- `generate sequence`: refused; never imitate it in a handler. A readable number: `pattern` plus a `unique` constraint (never gap-free).
- `pii` (or `personal`), `secret`, `pii special <category>`, `pii criminal`, `pii|secret reason "<text>"`, `secret scope subject|namespace|global`: compliance markers on every concept holding personal data or a credential.

### Commands

To start a whole record, see [propose records](references/propose-records.md).

See [commands](references/commands.md) for details on inputs, reads, validation, productions, responses and handlers.

- `command <Name>`: one decision; share a slice only for the same decision from different callers.
- `<name> <Type> [generated] [identifier]`: input; `identifier` names the event source.
- `reads <ReadModel> [as <alias>] [by <property>]`: state the decision consults as `<alias>.<property>`; needs `command reads protected` and a view keyed by `$eventSourceId`, never by payload (`PLAY0781`); v75 adds stream and reducer reads (`references/commands.md`). A `by` block of key parts is authoring-only.
- `validate` block: property rules (`<property> <operator>`; on a concept without the property) and `require <condition>` whole-command conditions, each optionally with `message "<text>"` and `severity error|warning|information`.
- Rule operators: `not empty`, `min`, `max`, comparisons (`==`, `!=`, `>`, `>=`, `<`, `<=`), `length ==`, `decimals <=`, `all >`/`all >=`, text tests (`[not] contains`, `starts with`, `ends with`), `matches email|"<regex>"`; `rule <Name>` with a body for what only code can state (a bare one is authoring-only), or a `file`/fenced block under `validate`. `require` may add and subtract `Int`/`Decimal` terms on the left. Types, clock operands and operator precedence: see commands.
- `authorize <policy expression>`: who may call; enclosing module and feature gates also apply.
- `produces <Event>` with `for <property>`, `tag <value>` and `<property> = <source>` lines: records a fact. Default.
- `produces when <condition>` with the event name and its block beneath: only when it holds; evaluated independently. Operands: command properties (optional: only `== null`/`!= null`), literals, enum members, clock operands; no read paths.
- `produces event <Name>` with `<name> <Type> = <source>`: single-producer inline event. Allows a rename-only `id`; extract for `generation` or `public`.
- `produces operation <Name>`: declared external work (automation).
- `returns <property>` or a `returns` block of `<name> = <source>`: the response.
- `calendar "<IANA id>"` / `calendar from $context.<member>`: the zone for this command's clock operands.
- `concurrency` with `eventSource`, `sourceType`, `streamType`, `streamId`, `events`: the intended append-check scope; not bound for execution, never with `reads`.
- `handler` with unconditional `produces`: body supplies whole payloads; the model fixes event types, count, order and destinations.
- `handler` with bodyless `implementation`: binds as pending (`PLAY0695`); attach one verified body before target execution.
- `may produce` inside `handler`: declares allowed events and destinations when the body must choose events, count or order. Never combine with `produces`.
- `stream …` (`cratis-screenplay-streams-and-consistency`) and `available …` (`cratis-screenplay-availability`).

### Events and constraints

See [events and constraints](references/events-and-constraints.md) for names, evolution, sharing and uniqueness.

- `event <Name>` with property lines: a past-tense fact; may have no properties. The event source id is never payload.
- `subject` after an event property: whom the fact is about; report-only.
- `tag <value>`: stored on each occurrence.
- `id "<old name>"`: keeps the stored name after a rename.
- `event <Name> generation <n>`: a new shape of a stored event; keep every earlier generation.
- `public event <Name>`: a contract other applications may use.
- `event <Name> from "<origin>"`: another application's contract; implies `public`.
- `constraint <Name>` with `unique <property>[, <property>] on <Event>`: one holder across sources. Prefer one required key (Chronicle joins composite parts with `-`, so parts containing `-` can collide); a rename triggers reindexing.
- `unique event <Event>`: at most one per event source.
- `no overlap <start> for|until … on <Event> [per <property>]` with `buffer before|after`: bookings that must not collide (see events and constraints).
- `released by <Event>`, `message "<text>"`, `ignore casing`: release, rejection text, case-insensitive values.
- `constraint` with `file <path>`: uniqueness already in code; prefer declarative forms.

### Read models and projections

Read [projections](references/projections.md) for mapping rules (`every`/`all`, templates, dictionaries, arithmetic), [read identity](references/read-identity.md) for wrong lookups, or [projection replay](references/projection-replay.md) for replay errors.

- `readmodel <Name>` with properties; `key` marks identity, several `key`s a composite key.
- `passive`: replayed for command decisions only; never stored or queried.
- `projection <Name> => <ReadModel>`: the default view builder.
- `from <Event>[, <Event>]` with mapping lines: creates or updates the selected instance.
- `update only` on a root `from <Event> key <property>` (ESM v82) never creates a row ([projections, with Stage's limits](references/projections.md)).
- `key <expr>` on a `from`, or a `key` block of `<part> = <expr>`: select by payload value or composite key. `key literal "<text>"`: one summary instance for every event.
- `every` [`exclude children`]: mappings for every subscribed event.
- `all` [`include unmatched joins`]: every event type, one instance per event source (rare; projection level).
- `join <label> on <property>` with `with <Event>` blocks: keeps another entity's values current.
- `children <property> identified by <expr>` with `parent <expr>`, `insert first|last`, `sort by <path> [ascending|descending]`: a collection.
- `nested <property>` with `clear with <Event>`: an optional sub-object.
- `remove with <Event> [key <expr>]`: deletes the instance, or a child in `children`.
- `remove via join on <Event>`: in `children`, removes the child from all parents.
- `variant <ReadModel>` with `enters on <Event>`: an identity lives in one of several read models.
- `no automap` / `automap`: same-name copying off or back on.
- `sequence <Name>`: a non-default event sequence.
- Mappings: `target = <expr>` (or `set target to`), `set once`, `clear`, `increment`, `decrement`, `count`, `add … by`, `subtract … by`. Dictionary entries (dynamic keys, `remove`): see projections.
- Expressions: event paths, `$eventSourceId` (value, not dictionary key), `$eventContext.<member>`, `$causedBy.subject|name|userName`, literals. Backtick templates: `set` or `set once` scalar text in `from` or `join`. Arithmetic: one `<a> * <b>` after `add`/`subtract … by`.

### Reducers, graphs and sinks

Read [reducers, graphs and sinks](references/reducers-graphs-sinks.md) when a projection cannot express the view or the question is about paths.

- `reducer <Name> => <ReadModel>` with `on <Event>` rules, each with a body, and an optional `from <Source>[.<Stream>]` filter: code over previous state and event; keyed by event source id.
- `graph <Name>` with `node` types (one required scalar `key` each) and `edge <Name> source <Node> target <Node> [identified by <property>]`: a relationship view.
- `projection <Name> => graph <Graph>`: node handlers by `key`, edge handlers by `source`/`target`; `detach` on node removal or edges dangle.
- `query … graph <Graph>`: `match`, `optional match`, equality `where`, mapped `return` and one-hop `collect`.
- `sink <Name> for readmodels|graphs`: declare storage; select it with `sink <Name>` on a read model or graph.

### Queries

See [queries](references/queries.md) for result shapes, parameters and scope.

- `query <Name> => <ReadModel>[]` or `<ReadModel> optional` with `by`: list or keyed lookup. Declarative required singles and unkeyed optional singles do not bind.
- `observable`: live delivery instead of snapshot; use for open views.
- `by <name> <Type>`: caller key for optional lookup or list narrowing; a `by` block names composite parts for an optional lookup.
- `filter <name> <Type> [optional]`: for read-model lists only; equality on a same-named property with matching scalar type.  A child-collection value is matched with `matching <collection>.<member> contains <filter>` (see queries). `from <source>` is authoring-only.
- `filter <field> <op> today|now [± N unit]` and `calendar "<IANA id>"` / `calendar from $context.<member>`: a fixed clock row filter on an unkeyed list, and the zone for its tones and filters (see queries).
- `scoped to identity|global`: rows beyond the tenant default. Authoring-only; pair `global` with `authorize`.
- `authorize <policy expression>`: a refusal is a denial, not an empty list.
- `narrow <Policy>`: drops each row of a list the policy denies for the caller; one per query.
- `performer` with one `file` or fenced body: opaque read for logic a projection cannot express; not for an observable single or optional result.

### Context, identity and provided values

Read [context and identity](references/context-and-identity.md) when an expression reads the call, caller or configuration.

- `$context.command|arguments|tenant|occurred|causedBy|causation|identity` (call), `$identity.id|name|userName|isAuthenticated|roles|claims.<name>` (caller). In `produces` only `$identity.id|name|userName|<claim detail>`, `$context.occurred`, `$context.causedBy.*` execute; audit specs need `given identity`.
- `$env.<NAME>`: deployment configuration; authoring-only in conditions and mappings.
- `identity` block of `<name> <Type> from claim "<claim>"` or `from query <Query> by <expr>`: caller details (ESM v81; never authorization).
- `context` block of `<name> time zone`: per-call zones for `calendar from`.
- `provide <name> <Type> [optional] from <literal|expr|host|query <Query> by <expr>>` or with a body: a `$context` value beneath; nearest wins.

### Policies, personas and purposes

Read [policies and purposes](references/policies-and-purposes.md) for access gates, roles and personal-data purposes.

- `policy <Name>`: a named access rule; one `require` over `authenticated`, `anonymous`, `role "<role>"`, `claim "<claim>" matches subject|"<value>"|<path>` with `not`, `and`, `or` and parentheses, or one `file` or fenced body instead.
- `reads <ReadModel> [as <alias>] [by <property>]` in a policy decides from recorded state (absence denies); `<input> <Type>` lines declare typed inputs that `authorize <Policy>` maps.
- `authorize <policy expression>` on module, feature, command or query: nested gates only narrow. Spec each declarative gate with an allowed and a refused `given caller` (`then denied`).
- `persona <Name>` with `goal`, `policy`: a kind of person; specifications run as one.
- `role <Name>` (top level): `description`, `carries <Role>` (or a `prefix:name` role another system owns), `operator only`; see the policies reference.
- `purpose <Name>` (`basis`, `interest`, `condition`, `authorization`, `subjects`, `retention`, `recipient`, `transfer … safeguard`, `erasure exception`): why personal data is used. Report-only.

The rest of the language (reactions, systems, workflows, captures, screens, specifications, availability, authentication, extensions) is in the [language map](references/language-map.md).

## Rules that prevent the common mistakes

- Events are past-tense facts with one purpose each.
- Mappings copy values; accumulate with `add`/`subtract` in the projection or compute in a `handler`.
- Rules and policies cannot refer to a `generated` property.
- Property names start with ASCII `a`–`z` or `_` after any `@` escape (`quantity Int`). Uppercase-leading lines are not properties (`PLAY0016` outside commands). `_subject`, `__subject` and `__subjects` are reserved only at read-model top level (`PLAY1257`).
- A key on one `from` does not carry over to another; remove with the same key rule that created the row.
- One projection or reducer per read model (`PLAY0191`).

## Related skills

- `cratis-modeling-discover-timeline` before encoding an unresolved ownership decision.
- `cratis-screenplay-specify-outcome` to prove destination, payload and view.
- `cratis-screenplay-edit-workspace` to change a model through reviewed proposals.
- `cratis-screenplay-handoff-slice` when the slice is ready for implementation.
