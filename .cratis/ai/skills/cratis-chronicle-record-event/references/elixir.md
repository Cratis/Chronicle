<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/elixir.md -->
# Record events in Elixir

Names here are illustrative. With `:cratis_chronicle` in the Mix dependencies, define the fact and declare its fields in a `schema` block: the SDK derives the schema from them and serializes snake_case keys as camelCase.

```elixir
defmodule GateOpened do
  use Cratis.Chronicle.Events.EventType, id: "gate-opened", tags: ["access"]
  schema do
    field :opening_width, :integer
  end
end

defmodule GateSource do
  use Cratis.Chronicle.EventSources.EventSource, name: "Gate", description: "Access gate"
  stream "Shift", concurrency: [:event_source_id, :event_stream_id]
end
```

Supervise `{Cratis.Chronicle.Client, event_store: "access", event_types: [GateOpened], event_sources: [GateSource]}` with the connection configured for the target kernel. Register other event modules used by the writer too. A source ID is a binary instance key. Use the event log unless targeting another sequence; `:client`, `:namespace` and `:event_sequence_id` select the history (defaults: `Cratis.Chronicle.Client`, configured namespace, `"event-log"`).

## Declare and append

```elixir
alias Cratis.Chronicle.EventSequences.{AppendResult, EventForEventSourceId, EventLog, EventSequence, Streams}
event = %GateOpened{opening_width: 120}
opts = [namespace: "terminal-west"]
case EventLog.append_with_result(gate_id, event, opts) do
  {:ok, result} -> {:ok, result.sequence_number}
  {:error, %AppendResult{} = r} -> {:error, {r.constraint_violations, r.concurrency_violations, r.errors}}
  {:error, reason} -> {:error, reason}
end
```

- Keep `:id` stable. Generation defaults to 1. Set `generation: 2` on the current shape and `generation_for: GateOpened, generation: 1` on a historical module for that same ID; see `cratis-chronicle-evolve-event`. Declare nested types on the `schema do ... end` fields; the `types:` option was removed in 5.0 and raises `CompileError`. `public: true` exposes the type to other stores, not the event itself.
- Declare `tombstone: true` on a terminal type, `compensation_for: GateOpened` on its compensating type. Use `subject: :operator_id` on an event with that subject field. An explicit append `:subject` wins; otherwise the kernel falls back to the source ID when no subject is supplied.
- For a declared route, `EventLog.append(gate_id, event, opts ++ [event_source: GateSource, event_stream: "Shift", event_stream_id: shift_id])`. Source and stream accept descriptions and default concurrency dimensions (source ID/type and stream ID/type). Inspect `Cratis.Chronicle.EventSources.describe!([GateSource])`. A bad route returns an error before anything is sent: `{:error, {:unknown_event_source, reference}}`, `{:error, {:event_stream_does_not_belong_to_event_source, source, stream}}` or `{:error, {:event_routing_contradicts_event_source, source, dimension, expected, actual}}`. For free-form routing supply `:event_source_type`, `:event_stream_type`, `:event_stream_id`; omission leaves routing to the kernel.
- Override `occurred: occurred_at` with a `DateTime` for historical occurrence; otherwise the kernel timestamps. `tags: ["inspection"]` merges plain tags with type tags. Propagate `correlation_id: workflow_uuid`, `causation: entries` (list of `Cratis.Chronicle.Auditing.CausationEntry`) and `identity: actor` (`Cratis.Chronicle.Identity`) for workflow, causes and actor respectively. Neither identity nor correlation is the subject.
- For a state-dependent write, `concurrency_scope: [sequence_number: tail, event_source_id: true]` (a boolean: the source ID comes from the append) overrides definition dimensions. Narrow by `:event_source_type`, `:event_stream_type`, `:event_stream_id`, `:event_types` as needed. Without configured guards plain append doesn't protect a previous read. Re-decide on conflict; do not blindly retry after transport failure.
- `EventLog.append_many_with_result(gate_id, facts, opts)` returns the assigned `sequence_numbers` on success. Use `append_many` when only success/error is needed. For a mixed-source atomic batch build an ordered list of `%EventForEventSourceId{event_source_id: gate_id, event: event, event_source: GateSource, event_stream: "Shift", event_stream_id: shift_id}` and call `EventLog.append_many_for_event_sources(entries, opts)`. Put routing and concurrency on entries; use one scope per source; unequal scopes for the same source return `{:error, {:duplicate_concurrency_scope, event_source_id}}`. Tags, occurrence and subject can vary per entry; identity and causation are batch-level, not independent per event.

## Prepare, commit and wait

- `{:ok, prepared} = EventLog.prepare(event, opts)` captures serialized content. `EventLog.append_prepared(gate_id, prepared, opts)` requires the owning client, namespace and sequence. `Streams.verify_content(position, prepared, opts)` distinguishes `:equal`, `:different`, `:unavailable`; unavailable evidence does not justify another append.
- `Cratis.Chronicle.decide(fn _unit -> EventLog.append(gate_id, event, opts) end)` buffers on the current unit. Propagate errors: an error tuple rolls back, other returns request commit. Report success only on outer `{:ok, value}`. For explicit ownership use `Cratis.Chronicle.Transactions.UnitOfWork.begin()`, `commit(unit)` or `rollback(unit)` on that module. `EventSequence.transactional(sequence)` exposes a transactional wrapper for `TransactionalEventSequence.append/4` and `append_many/4` in `Cratis.Chronicle.EventSequences`. Do not use the immediate `*_with_result` or append-and-wait helpers to stage writes.
- `EventLog.append_and_wait_for_completion(gate_id, event, opts)` waits for observer progress. Check `completion.success` on `{:ok, completion}`. `EventLog.wait_for_sequence_number(position, opts)` waits separately for an accepted position (default wait timeout 5 seconds). A timeout does not undo acceptance.

## Schedule a later fact

A schedule is stored intent: Chronicle appends the event once, as the identity that scheduled it, when it is due, so no timer, poller or cron job is needed. Nothing takes a sequence number or reaches an observer before then, and an event type with personal or protected data is rejected.

```elixir
alias Cratis.Chronicle.EventSequences.ScheduledAppends.ScheduleResult
case EventLog.schedule_append("trial:#{vessel_id}", ends_at, vessel_id, %TrialEnded{}, opts) do
  {:ok, %ScheduleResult{status: :rejected, errors: errors}} -> {:error, errors}
  {:ok, %ScheduleResult{} = result} -> {:ok, result.revision}
  {:error, :scheduled_appends_not_supported} = error -> error
  {:error, _reason} = error -> error
end
```

- The key comes from the business meaning and is unique in the sequence: scheduling a pending key replaces it, the same content again changes nothing. Options are those of `append/3` plus `:occurred`.
- To record a fact and its due follow-up together, `EventLog.append_many_with_schedules(entries, [%Cratis.Chronicle.EventSequences.ScheduledEvent{key: key, due: due, event: entry}], opts)` commits both or neither; `{:error, {:append_errors, errors}}` with `"SchedulesDelivering"` can be retried. It is refused inside a unit of work (`{:error, :schedules_in_unit_of_work}`).
- `EventLog.cancel_scheduled_append(key, opts)` returns a `CancelResult`; `CancelResult.cancelled?/1` says the event will never be appended. `get_scheduled_append(key, opts)` and `get_scheduled_appends(event_source_id: id, state: :pending, limit: 100)` read schedules, earliest due first.
- Against a kernel without the capability every call returns `{:error, :scheduled_appends_not_supported}` and sends nothing.

## Inspect and maintain history

- `EventLog.get_for_event_source(gate_id, opts ++ [event_types: [GateOpened], decode: true])` returns matching decoded events instead of raw wire events. Add source type or stream type/ID filters as needed. `EventLog.get_from_sequence_number(position, opts ++ [event_source_id: gate_id])` reads forward, optionally filtering types. Verify the assigned position and content in the writer's exact history.
- `Streams.get_metadata_at(position, opts)` or `Streams.get_metadata(positions, opts)` retrieves envelopes without payloads. `EventLog.has_events_for?(gate_id, opts)` checks existence. `EventLog.get_tail_sequence_number(gate_id, opts)` finds a scoped tail; `EventLog.get_next_sequence_number(nil, opts)` returns sequence-wide tail plus one (0 if empty), not a reservation. `EventLog.get_tail_sequence_number_for_observer(GateReactor, opts)` narrows to handled event types.
- Normally append a corrective fact to the same source. `EventLog.compensate(position, correction, opts)` links a declared compensation and inherits original routing and subject; check the append result.
- `EventLog.complete_stream("Shift", shift_id, opts)` closes a named stream. For a narrower scope, `scope = opts ++ [event_source_id: gate_id, event_stream_id: shift_id]`; `Streams.complete_scope(scope ++ [expected_tail_sequence_number: tail])` refuses a changed tail. Inspect `Streams.scope_completed?(scope)` or `Streams.closed(opts)`; each closed entry's `origin` is `:complete_stream` (manual) or `:closing_event`.
- `Streams.reopen_scope(reason, scope)` reopens only a manual completion with exactly those dimensions. `{:error, :closed_by_event}` means a closing event owns the closure: append its configured reopening event instead (`cratis-chronicle-constrain-append`). `{:error, :not_completed}` means no exact manual closure exists; a broader covering closure is not reopened by a narrower scope.
- `EventLog.redact(position, reason, opts)` targets one position; `EventLog.redact_for_event_source(gate_id, reason, types, opts)` targets a source. `EventLog.copy(gate_id, replacement_id, types, opts)` requests a copy; `types = []` means all types. Redaction is not a business correction.

For historical ingestion and startup fixtures see [Import and seed](elixir-history.md). For identity, causation and correlation, owning a unit of work yourself, and the table of append errors with the reaction to each, see [Audit context, units of work and errors](elixir-context.md).

## Not supported in this SDK

- No typed source-ID requirement or operation builder: validate the binary key at your boundary and build an ordered entry list. No public prepared-batch helper: use an ordinary atomic batch, not a loop of prepared appends.
- No ordinary keyed append, named-tag append, ambient named-tag enrichers or audience declarations. Reconcile uncertain writes before retrying; use plain tags for classification and enforce authorization separately. Import-only metadata is not an ordinary append option. No serialization-time payload provider: construct the complete event before preparing or appending.
- No automatic HTTP response completion or append notification feed: finish the owned decision before responding; instrument the result locally or register a durable reactor.
- No in-place revision, erased-properties read, paged/latest query or routed seed-entry builder: append corrective facts, use ordinary forward reads or a dedicated read model, and use explicit import entries for routed historical data.
