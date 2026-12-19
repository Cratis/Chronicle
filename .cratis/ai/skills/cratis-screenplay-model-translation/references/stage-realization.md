<!-- cratis-ai-managed: skills/cratis-screenplay-model-translation/references/stage-realization.md -->
# Translations in Stage

Stage semantic runs, Cratis application rendering and generated handler fixtures have separate admission rules. Success on one path does not imply success on another.

## Semantic runs

Use the Stage specification runner's semantic engine to test behavior within a specification's own slice. Inspect each outcome, including `Unsupported`; a written report or a zero process exit code is not a pass. The structural engine refuses directed Translate slices; use the semantic engine for them. Stage refuses event-tag expectations in semantic runs and generated fixtures (`STAGE-ESM-016`); use Screenplay's reference evaluator to assert tags.

- Inbound: supply foreign history with `given` and deliver with `when append`. The run overlays history per key, suppresses unchanged overlays and settles capture appends. It supports `children` with append rules but not child maps, root `map`, `nested`, or external record capture actions. This is not live inbox transport.
- Outbound: event-target projections can combine top-level assignments from several private input facts at the same event source, publishing when the result is complete and changed. They can compare against a given public fact. The output is a fact in the run, not an outbox delivery. The admitted fold excludes `every`, joins, child/nested scopes, removals, `clear` and custom keys. Opaque event-target reducer bodies are not executed here.

## Application rendering: inbound

- A `source events` capture becomes a reactor subscribed to the origin's inbox, with a handler per source event. It appends the private events to the local event log, never the foreign contract.
- Supported: one origin, a key on every source event, private append targets, mapped fields that exist on at least one source event with the target property's type (no coercion), and literal mappings.
- Refused: `map`, `children` and `nested` (a capture with child appends is refused as a whole), expression guards, guard paths with `.`, guards over list or record fields, and transitions over values that are not text, numbers or Booleans. Stage never replaces a refused guard with an unconditional append.
- Typed keys must be required scalar text, UUID or whole-number values, or non-enumerated concepts over them, with the same type on every source event and append. Stage does not convert a typed key to text.
- Capture state is rebuilt from the inbox up to the delivered event, so retries and replays see the same state; `is event source` narrows that read to the key's own source. Local appends are idempotent per delivery.
- External-system captures (`source api`, `source webhook`, `source message`) are not generated: the host application implements that integration.

## Application rendering: outbound

- An event-target projection becomes a reactor that observes the private events and appends the public event to the outbox, not the local event log.
- Supported: per-event-source scope keyed by the event-source identity, with top-level mappings from a source property, a literal or the event-source identity.
- Each source event must supply every required public property across its `from` clauses; a publication that needs another event to fill a required property is refused. Optional properties keep their previous public value.
- Before publishing, the reactor reads the last public event of that type for the same source from the outbox and appends only when the record differs.
- Refused: `every`, joins, child scopes, custom or composite keys, `clear` and operations other than plain assignment.
- An event-target reducer renders when it is the only publisher of an untagged public event declared in its outbound slice. Its key must be the event source and its modeled result kind must be state-or-delete. Supply one pure `on` body per distinct private local input; it must actually return state. No state fails the handler instead of retracting the public event. An identical result is not republished.
- A `Translate` slice that also holds reactions is refused; put translation reactions where Stage does not need to render them, or express them as a capture or publication.

## Generated fixtures

- **Direct handler:** use one unrouted `when append` that selects exactly one inbox capture or outbox projection handler in the declaring slice. Give that capture's own foreign events or explicitly sourced private facts that do not trigger the selected handler. For outbound, the input needs an explicit `for`; neither earlier triggering facts nor earlier public facts are allowed as history. Assert ordered events belonging to the selected handler, or `then no events`. Use complete comparable typed values and lossless sources. Fan-out, cascades, append-time constraints and authored redelivery need separate tests; generated fixtures do not prove transport, checkpointing or replay delivery.
- **Given-only read model:** supply only explicitly sourced, unrouted private events declared in the Translate slice and assert exactly one read-model presence or absence, with no action or mixed outcomes. The read model may belong to another slice in the same application. This exercises the generated projection; it does not settle foreign history or execute a capture.

Inspect `Refusals` on the render plan even when application rendering succeeds: Stage can omit unsupported specifications and list them as warnings. Application-contract and safety refusals still block rendering. Use an admitted semantic run for model behavior and separate runtime tests for the transport guarantees needed in production.
