---
name: cratis-screenplay-model-translation
description: Use when a Screenplay model must cross an application boundary - turning external records or another application's public events into private local facts (inbound), or publishing a private fact as a public contract (outbound). Not for reacting to a local fact (use cratis-screenplay-model-automation), not for transporting public events in Chronicle code (use cratis-chronicle-publish-contract), and not for building a reusable provider package (use cratis-screenplay-author-extension).
compatibility: Requires the Screenplay CLI.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-model-translation/SKILL.md -->

# Translate across a boundary

## Contents

- What a translation is
- Choose the form
- Default path: capture outside records
- Consume another application's public events
- Publish a public contract
- How captures behave
- Capability catalog
- Boundary rules
- Realization and tools
- Off the default path

## What a translation is

Only `Translate` slices cross model boundaries. Each has one direction:

- **Inbound** turns outside occurrences - records from an external system, or another application's public events - into **private** events this application owns.
- **Outbound** turns this application's private events into exactly **one public event**: a stable contract other applications consume.

Events are private by default, and no command may produce a public one. Keep outside vocabulary, identifiers and shapes out of private events, and private detail out of public ones. A translation does one job: follow-up work on a captured fact belongs in an `Automation` slice (`cratis-screenplay-model-automation`).

Example names are illustrative.

## Choose the form

| The outside offers | Use | Slice |
| --- | --- | --- |
| Records or snapshots from an API, webhook or message topic | A capture with `source api`, `source webhook` or `source message` | `direction inbound` |
| Public events from another Cratis application, where local facts depend on what changed | A capture with `source events` | `direction inbound` |
| Public events, where each occurrence maps one-to-one to a local fact or command | A reaction on the foreign event | `direction inbound` |
| This application owns a fact others need | A projection that targets the public event | `direction outbound` |
| A public event derived from one private occurrence at a time | A reaction that produces the public event | `direction outbound` |

Always declare `direction`. A `Translate` slice without one is treated as inbound and is an error (`PLAY0614`) as soon as it uses public events.

## Default path: capture outside records

Declare an inbound slice, its private events and a capture keyed by stable provider identity. Translate values in `map`, guard appends by the change that matters, and specify first observation, unchanged redelivery and meaningful changes.

Before appending, the adapter must verify source authenticity and tenant/entity ownership, and validate shape, business preconditions and nonblank identities. Test unauthorized and malformed inputs at the adapter and assert no append. Source metadata and record fixtures do not enforce this boundary. For `source webhook`, verify the provider's own signature and publish the [endpoint contract](references/webhook-contract.md). Map provider time from a validated input field, not `$context.occurred` (observation time for records).

```play
module Rentals
  feature Stations
    slice Translate ImportStations
      direction inbound
      event StationListed
        name     String
        capacity Int
      event StationClosed
        closedAt DateTime
      capture CityStations
        source api
          api CityOpenData
          route /stations
          poll 5m
        key stationId
        map
          status = state translate
            "aktiv" => open
            "stengt" => closed
        append StationListed
          when added
            name     = $.name
            capacity = $.capacity
        append StationClosed
          when status from "open" to "closed"
            closedAt = $context.occurred
      specification ListingANewStation
        when capture CityStations
          stationId = "station-7"
          name      = "Harbour"
          capacity  = 20
          state     = "aktiv"
        then StationListed
          for "station-7"
          name     = "Harbour"
          capacity = 20
      specification SeeingTheSameStationAgain
        given capture CityStations
          stationId = "station-7"
          name      = "Harbour"
          capacity  = 20
          state     = "aktiv"
        when capture CityStations
          stationId = "station-7"
          name      = "Harbour"
          capacity  = 20
          state     = "aktiv"
        then no events
      specification ClosingAStation
        given clock "2026-03-01T08:00:00Z"
        given capture CityStations
          stationId = "station-7"
          name      = "Harbour"
          capacity  = 20
          state     = "aktiv"
        when capture CityStations
          stationId = "station-7"
          name      = "Harbour"
          capacity  = 20
          state     = "stengt"
        then StationClosed
          for "station-7"
          closedAt = "2026-03-01T08:00:00Z"
```

Check it:

1. `screenplay <model-folder> --warnaserror` with no scope in effect: pass no `--scope`, and confirm with `--print-gate` that the validation gate sets no scope (or pass `--no-gate-file` to bypass the gate deliberately). Only then is it a whole-application check; require exit 0.
2. `screenplay specs <model-folder>` runs every specification in the in-memory reference evaluator; require exit 0 with every specification executed and none unsupported. `--format json` gives a machine-readable report; `--filter <specification-address>` runs one.

In an MCP session, use the Screenplay server's read-only `run-specifications` instead of step 2; see Review, compare and apply in `cratis-screenplay-edit-workspace`. Non-event `source` blocks are metadata (`PLAY0270`); specifications supply records without contacting a provider.

## Consume another application's public events

Declare each foreign event with its origin - the producing application's event store name, as an opaque quoted string - and read them with `source events`. Present earlier events with `given <Event>` and the new one with `when append <Event>`.

The common key type carries over to local appends. Without `is event source`, the optional `for` denotes the foreign event's own opaque source, which may differ from the key. Verify the producer's contract and origin; declaring them does not authenticate delivery. See [Source-keyed foreign events](references/translation-scenarios.md).

## Publish a public contract

Declare one `public event` without an origin and build it from private events with an event-target projection. Publish only the fields consumers need; the public event is a promise, so keep its shape stable.

AutoMap copies same-named properties. The reference evaluator folds private history per event source and publishes when all required properties have values and the result differs from the last public fact for that source. The public fact retains the input's event source; unset optional properties are empty. Stage rendering requires each input to supply all required properties itself. See [Publication and outbox history](references/translation-scenarios.md); use `cratis-chronicle-publish-contract` for transport.

## How captures behave

- **State per key.** Compare mapped observations per key. Every append uses that key as its event source.
- **First observation is `added` only.** `when added` holds; field-change, `and`/`or` and `from ... to` guards do not. Expression guards and unguarded appends do evaluate.
- **Records versus events.** A record replaces the remembered state. A public event *overlays* its top-level properties onto the remembered state: absent properties keep earlier values, objects and lists replace whole. Absence from one event is not evidence that something disappeared.
- **Unchanged input.** Change guards do not fire on identical observations; an unchanged event overlay skips all appends. A record capture still evaluates expressions on current state and runs unguarded appends. See [An unchanged record with a still-true guard](references/translation-scenarios.md).
- **Order.** The root's appends run first in authored order, then each `children` collection (current children, then removed ones), then each `nested` record.
- **Removal.** A missing child identity or disappeared nested object can trigger `removed`; reordering is not a field change. Root removal never fires because there is always a current root. Model whole-entity disappearance explicitly, e.g. with a provider tombstone and a field transition.
- **Keys.** Event captures reject missing, null and blank text keys. Record evaluation requires a scalar key matching the append identity type (usually text, e.g. `"1201"`, not `1201`), but accepts blank text; reject it in the adapter.
- **Failure is not rollback.** The reference checks record shape and identities before appending, then settles each append before evaluating the next. Rejection or Unsupported stops the scenario; prior accepted facts and projections remain. A record fixture neither persists capture state nor acknowledges delivery.
- **Specifications run one slice.** A specification runs its own slice's captures, reactions and publications, then their cascade; other slices' do not run.

## Capability catalog

### Slice and contracts

| Construct | What it does / when |
| --- | --- |
| `slice Translate <Name>` | The boundary slice. Holds captures, translation reactions and event-target projections; captures anywhere else fail to bind. |
| `direction inbound` | Outside occurrences become private local events. Declare once, directly in the slice. |
| `direction outbound` | Private local events become this slice's one local public event. |
| No `direction` | Treated as inbound; allowed only while the slice uses no public or foreign events. Avoid. |
| `event <Name>` | Private local event - the default for everything a translation records. |
| `public event <Name>` | Local public contract; produced only by an outbound translation. |
| `event <Name> from "<origin>"` | Typed foreign public event, consumed only inbound; `public event <Name> from "<origin>"` is equivalent. |
| `import <Qualified.Event> from "<origin>"` | Source-only public contract reference; cannot execute (`PLAY0268`). Declare the typed foreign event instead. |
| `public event <Name> generation <n> from "<origin>"` | A generation of a foreign contract; generation before origin, every earlier generation declared too. |

Inline `produces event` declarations cannot carry `public` or an origin; declare those events standalone.

### Capture header and sources

| Construct | What it does / when |
| --- | --- |
| `capture <Name>` | Declares a change-data capture in an inbound translation. |
| No `source` | Omit for a record capture that needs no integration metadata. |
| `source api` | Describes polled snapshots. |
| `api <Name>` | Names the API. |
| `route <path>` | Names the API route. |
| `poll <interval>` | Describes the polling cadence. |
| `source webhook` | Describes pushed records. |
| `path <path>` | Names the webhook route. |
| `source message` | Describes records from a message topic. |
| `topic <name>` | Names the topic. |
| `source events` with one or more `from <Event>` | Reads foreign public events from one origin; names may be qualified by their owning scope. |
| `key <property>` | Required (`PLAY0268` without it). The source property that identifies one instance across observations; it also selects the local event source. |
| `key <property> is event source` | `source events` only, single property: asserts every incoming event's own source equals the key; a mismatching fixture `for` fails the run, and a fixture without `for` uses the key. |

Non-event source kinds and settings are free-form metadata the compiler does not validate; check what the integration accepts.

### Map

A `map` block may sit at the capture root or inside `children` or `nested`. Its operations apply in order; untouched fields pass through.

| Construct | What it does / when |
| --- | --- |
| `<property> = <source>` | Renames a source field onto a property. |
| ``<property> = `${a}-${b}` `` | Builds a value from a template of source fields. |
| `<property> = <source> translate` + `"<outside>" => <member>` lines | Replaces outside values with model values, such as enum members. |
| `split <source> by "<separator>"` + one target property per line | Splits one value into several properties. |

### Append and guards

| Construct | What it does / when |
| --- | --- |
| `append <Event>` | Appends a private local event; mappings sit under its `when`, or directly under `append` when unguarded. |
| `tag <identifier>` / `tag "<text>"` | Adds a static tag to the append; nonliteral and blank values are refused (`PLAY0268`). |
| `when added` | First observation of the key, child or nested record. |
| `when removed` | Child identity or nested record disappeared; mappings use the previous item. Never holds at the root. |
| `when <field>` | The mapped field changed. |
| `when <a> or <b>` / `when <a> and <b>` | Any / all of the fields changed; `and` and `or` cannot mix. |
| `when <field> from <value> to <value>` | A specific transition of mapped values. |
| ``when `<expression>` `` | A Boolean over the mapped current record: fields, text/number/Boolean/`null` literals, `==` `!=` `<` `<=` `>` `>=`, `&&` `||` `!`, parentheses. A lone field is true when it holds `true`; ordering compares numbers only. Anything else is `PLAY0268`. |
| No `when` | Runs on every record capture observation, or on every changed overlay of an events capture. |

### Append mappings

| Source | What it supplies |
| --- | --- |
| `$.<field>` | A field of the current item (record, child or nested record), falling back to the enclosing record; no dotted traversal. |
| `$context.occurred` | Observation time for records, incoming occurrence for events; supply `given clock` in specifications. |
| `"text"`, `42`, `true`, `null` | A literal, checked against the target property's type. |
| `<enum member>` | A member of the target property's enumeration. |

`$env.<NAME>`, other `$context.` members, raw expressions and bare paths that are not enum members are refused (`PLAY0268`).

### Children and nested

| Construct | What it does / when |
| --- | --- |
| `children <collection> identified by <field>` | One scope per collection element, compared by identity; optional `map`, then appends. |
| `nested <property>` | One scope for a single child object; optional `map`, then appends. |

For a list in a public event, choose between copying the whole list into a list property of the same shape (`lines = $.lines`) or one event per element with `children`.

### Translation reactions and publications

| Construct | What it does / when |
| --- | --- |
| `projection <Name> => <PublicEvent>` | Outbound default: folds private events per event source into this slice's public event. |
| `from <PrivateEvent>` | Selects a private input and the mappings applied to it. |
| `<property> = <field>` | Copies a source field; omit explicit mappings for fields AutoMap matches. |
| `<property> = <literal>` | Supplies a constant public value. |
| `<property> = $eventSourceId` | Copies the producing event's source; `$eventContext.eventSourceId` is equivalent. |
| `clear <property>` | Clears a folded public property in the reference evaluator; not admitted by Stage. |
| `every` | Applies shared mappings in the reference evaluator; not admitted by Stage. |

Other operations, joins, children, nested scopes and removals are not supported by reference publication.

| Construct | What it does / when |
| --- | --- |
| `reducer <Name> => <PublicEvent>` | Outbound custom fold; Stage needs an event-source key, state-or-delete result contract and pure transitions that return state. The reference cannot execute opaque bodies. |
| `on <PrivateEvent>` | One reducer transition per private input; use when a projection cannot express the fold. |
| `reaction` `when <PrivateEvent>` ... `produces <PublicEvent>` with `for` | Outbound: one public event per private occurrence. |
| `reaction` `when <ForeignEvent>` ... `produces <PrivateEvent>` with `for` | Inbound: one-to-one translation of a foreign event. |
| `reaction` `when <ForeignEvent>` ... `invokes <Command>` | Inbound: let a local command decide; assert with `then invokes`. |

### Specification steps

| Step | Use for |
| --- | --- |
| `given capture <Capture>` / `when capture <Capture>` + field lines | Earlier and new records for any non-event capture. No state carries between specifications: give the baseline in each. |
| `given <ForeignEvent>` / `when append <ForeignEvent>` (+ optional `for`) | Earlier and new public events for `source events` captures and inbound reactions. |
| `given <PrivateEvent>` / `when append <PrivateEvent>` with `for` | Private history and the new fact for outbound publications. |
| `given <PublicEvent>` with `for` | The last publication, to prove an unchanged record is not republished. |
| `given clock "<instant>"` | Required whenever a mapping reads `$context.occurred`. |
| `then <Event>` with `for` | Assert a local append or publication and its event source. |
| `tag <identifier>` / `tag "<text>"` under a `then` event | Assert the exact ordered tags, duplicates included; repeat to list multiple tags. |
| `no tags` under a `then` event | Assert no tags; cannot repeat or mix with `tag`. Omit both forms to leave tags unchecked. |
| `then no events` | Redelivery, unchanged state or an incomplete publication produced nothing. |
| `then invokes <Command>` | A command an inbound reaction invoked, with the values it passed. |
| `then events in any order` | Compare expected events without order. |

Lists and objects in fixture values are indented blocks (`item` per element, `member = value` per field); Screenplay has no JSON values.

## Boundary rules

- Commands never produce public events; only an outbound translation publishes, and it produces exactly one public event type from private events only.
- An inbound translation consumes foreign events (or outside records) and appends private events only; nothing else may consume a foreign event.
- `source events` belongs only in an inbound translation, reads one origin per capture, and its key is a required property of every `from` event.
- Event-target projections and reducers belong only in an outbound translation; captures only in `Translate` slices.

Read [boundary diagnostics](references/boundary-diagnostics.md) when the compiler reports a translation error or warning.

## Realization and tools

- **Studio:** add a **Translator** slice; choose or change direction (**Make this an input translation** / **Make this an output translation**) and resolve flagged configuration. Inbound: **Add external event to translate from**, choose the public event, then **Add command** for a local decision or **Add CDC** for facts. Outbound: select private inputs, **Add projection**, then **Publish as this translation's public event**; verify the Public marker. In the capture editor, map fields to the record and appends, **Try it**, then **Save as specification**.
- **Stage:** semantic runs, application rendering and generated fixtures have different admission rules. See [Stage realization](references/stage-realization.md); check semantic outcomes and rendering Refusals separately.

Model authoring is SDK-independent; this skill has no SDK-specific steps. Use `cratis-chronicle-publish-contract` for SDK transport.

## Off the default path

- **Reassigned identifiers:** key by immutable instance identity, not display name. If provider and local keys differ, record their association when both are known; reconcile in the adapter when no unique match exists. A fixture with a local key does not test that lookup.
- **Corrections and reordering:** specify how to distinguish a new change from a stale or duplicate delivery before choosing guards.
- **Raw data:** exclude provider-only detail unless a local consumer needs it.
- **Reusable provider packages** belong in `cratis-screenplay-author-extension`; declarations do not activate a backend.
- **Specification shape** beyond these steps: see `cratis-screenplay-specify-outcome`.

Read [provenance](references/provenance.md) when checking attribution.
