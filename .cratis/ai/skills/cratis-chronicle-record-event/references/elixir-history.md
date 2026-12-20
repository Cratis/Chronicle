<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/elixir-history.md -->
# Import and seed in Elixir

## Import existing history

Use `Cratis.Chronicle.EventSequences.EventForEventSourceId` entries, not raw event structs. Import stages and validates before commit, preserves order within the import and assigns new positions. Ordinary writes can continue. Imports run outside an active unit of work.

```elixir
alias Cratis.Chronicle.EventSequences.{EventForEventSourceId, EventSequence}
alias Cratis.Chronicle.Imports
sequence = EventSequence.new("event-log", namespace: "terminal-west")
entries = Stream.map(rows, fn row ->
  %EventForEventSourceId{event_source_id: row.gate_id, event: row.event,
    occurred: row.opened_at, source_sequence_number: row.position,
    idempotency_key: row.external_id, named_tags: %{"facility" => row.site}}
end)
EventSequence.import(sequence, entries, progress: self())
```

Carry original route, subject, tags, correlation UUID, causation chain, identity and generation on entries when known. Source position is lineage, not a requested target position. `EventSequence.import_async(sequence, entries)` returns a task. Inspect the import result, not just successful upload. The default `:on_invalid` is `:reject` (commit nothing on invalid data); choose `:skip` only when partial acceptance is intended. `wait_for_commit: false` returns without waiting for final commit.

For independently produced batches:

```elixir
with {:ok, session} <- EventSequence.begin_import(sequence, import_id: import_uuid),
     {:ok, session} <- Imports.add(session, entries) do
  Imports.complete(session)
end
```

Retain the session returned by each `add`. `Imports.abandon(session)` discards staging. `Imports.reattach(import_uuid, opts)` reconnects in the same history; continue after `session.events_acknowledged`. Alternatively `EventSequence.import(sequence, original_entries, resume: import_uuid)` skips acknowledged entries; supply the same ordered input. `Imports.get(import_uuid, opts)` reads status; `Imports.observe(import_uuid, opts)` returns `{:ok, pid}` for progress messages to the caller (`:to` overrides recipient); `Imports.unobserve(pid)` stops it. With the enumerable helper use `progress: self()`.

Limit upload concurrency with `:max_chunks_in_flight` (4 by default), chunk size with `:max_events_per_chunk` below kernel limits, connection retries with `:max_chunk_attempts` (5 attempts), and delay with `retry_delay: fn attempt -> attempt * 100 end`. `:poll_interval` defaults to 500 ms while waiting for commit; `:timeout` defaults to 60 seconds per RPC. Resending an acknowledged chunk does not duplicate its events.

## Seed repeatable startup facts

Register the module in the client's `seeders: [GateSeeds]` and register the event types. Return the updated builder:

```elixir
defmodule GateSeeds do
  use Cratis.Chronicle.Seeding.Seeder
  alias Cratis.Chronicle.Seeding

  def seed(builder) do
    Seeding.for_namespace(builder, "terminal-west", fn scoped ->
      Seeding.for_event_source(scoped, "west-gate", [%GateOpened{opening_width: 120}])
    end)
  end
end
```

Use `Seeding.for(builder, GateOpened, gate_id, facts)` for a homogeneous list; `for_event_source` also accepts mixed types. Outside `for_namespace`, declarations are global. For explicit bootstrap use `Seeding.discover(builder, [GateSeeds])` with the configured builder and pass the returned builder to `Seeding.register/1`. Keep intended occurrences stable across startup; removing a declaration is not a deletion request.
