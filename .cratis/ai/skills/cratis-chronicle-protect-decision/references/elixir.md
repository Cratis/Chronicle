<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/elixir.md -->
# Read and stage the Elixir decision in the same process

## Contents

- Admission and stream reads
- Detached evidence and ownership
- Explicit append predicates
- Not supported in this SDK

Start the configured `Cratis.Chronicle.Client` against the target store, with the event modules registered and `read_models: [Bay]`. Names are illustrative. Let `Bay` project `BayAssigned` and remove the instance on `BayReleased`, both keyed by bay source ID. Use a binary ID and the same client, namespace and event log throughout.

```elixir
alias Cratis.Chronicle.EventSequences.EventLog
alias Cratis.Chronicle.ReadModels.DecisionReads

Cratis.Chronicle.decide(fn _unit ->
  case DecisionReads.get(Bay, bay_id, opts) do
    {:ok, %{instance: nil}} -> EventLog.append(bay_id, %BayAssigned{}, opts)
    {:ok, _busy} -> {:error, :bay_busy}
    {:error, reason} -> {:error, reason}
  end
end, opts)
```

`get` enrolls even a missing instance; outside a current unit it returns `{:error, :requires_unit_of_work}`. `decide` rolls back a returned error tuple or a raised exception (re-raising it). Otherwise it attempts commit and returns `{:ok, callback_result}` on success. Respond only after it returns. A race returns `{:error, %Cratis.Chronicle.ReadModels.DecisionConflict{violations: violations}}`; inspect the raw violations by source, then evaluate a new decision. A business rejection, read error or unknown commit outcome is not a confirmed race. `UnitOfWork.with_unit_of_work/2` raises on a decision conflict; use `decide` for the error-tuple flow.

## Admission and stream reads

- `DecisionReads.admit(Bay, opts)` checks local shape without querying the kernel: `{:ok, types}` describes the finite union of `from` and `removed_with` event types; `{:error, reason}` explains ineligibility. Both clauses must use the source ID. No joins (including joined removal), children, `from_every`, empty type sets, comma-containing type IDs or non-event-log projections.
- For a deterministic source fold instead, configure `reducers: [BayReducer]` with `use Cratis.Chronicle.Reducers.Reducer, active: false` and declared handled events. Pass its **model** to the same `get`. The client folds decoded source events through the observed boundary. Active reducers are refused.
- `DecisionReads.admit_for_stream(Bay, opts)` checks the same local shape. Inside `decide`, `DecisionReads.get(Bay, bay_id, "Shifts", shift_id, Keyword.put(opts, :event_source_type, "Bay"))` asks for a projection fold and guard restricted to that concrete stream. Route the events accordingly; guard filters do not route writes. Omit source type only if the decision spans classifications. Do not use the stream overload for a reducer: its fold and guard are source-wide.
- `get` and `get_detached` raise `Cratis.Chronicle.ReadModels.DecisionReadRefused` on refusal. In addition to shape errors, an empty or `"All"` stream type, a lookup that did not apply stream scope, or an incomplete fold cannot support this decision. Do not substitute an ordinary lookup. The reason atoms are `:reducer` (active reducer), `:join`, `:hierarchy`, `:not_event_log`, `:open_ended_event_types`, `:no_event_types`, `:not_event_source_keyed`, `:unsupported_event_type_id`, `:all_streams_not_supported`, `:stream_scope_not_supported` and `:fold_incomplete`; `admit` returns the shape ones as `{:error, reason}`.

## Detached evidence and ownership

Use `get_detached` with the same arguments (include `opts` for the stream form) when the unit is supplied separately. For example, inside a helper with the owner's `unit`:

```elixir
alias Cratis.Chronicle.Transactions.UnitOfWork

with {:ok, read} <- DecisionReads.get_detached(Bay, bay_id, opts),
     :ok <- UnitOfWork.add_decision_read(unit, read) do
  {:ok, read.instance}
end
```

`UnitOfWork.has_decision_reads?(unit)` and `UnitOfWork.get_decision_reads(unit)` inspect enrollment. Several reads of one source merge at the earliest boundary (absence takes precedence), union the types, and broaden unequal routing dimensions. Mixing an explicit event scope and an enrolled read on the same source raises. Keep commit/rollback in the owner, not helpers; if manually using `UnitOfWork.begin(opts)`, complete with `UnitOfWork.commit(unit)` or `UnitOfWork.rollback(unit)` and stop the Agent when finished.

## Explicit append predicates

For an explicit decision, retain the actual boundary and exact dimensions used by the read. For example, when only assignments and releases in one shift affected that read:

```elixir
alias Cratis.Chronicle.Events.ConcurrencyScope, as: Scope
alias Cratis.Chronicle.EventSequences.EventForEventSourceId

scope = Scope.new(observed_position)
  |> Scope.with_event_source()
  |> Scope.with_event_source_type("Bay")
  |> Scope.with_event_stream_type("Shifts")
  |> Scope.with_event_stream_id(shift_id)
  |> Scope.with_event_type(BayAssigned)
  |> Scope.with_event_types([BayReleased])

entry = %EventForEventSourceId{event_source_id: bay_id, event: %BayAssigned{},
  event_source_type: "Bay", event_stream_type: "Shifts", event_stream_id: shift_id,
  concurrency_scope: scope}
EventLog.append_many_for_event_sources([entry], opts)
```

- `Scope.for_event_source(position, event_types: types)` sets `event_source_id: true` (match the entry's source); `Scope.with_sequence_number(scope, position)` sets the observed upper bound. Pass `concurrency_scope: scope` to a single `EventLog.append` or `append_many`, or supply a scope per entry as above. Unequal explicit scopes for one source in a batch return `{:error, {:duplicate_concurrency_scope, id}}`.
- `Scope.expecting_no_matching_event(event_source_id: true, event_types: types)` asserts absence; `Scope.expecting_no_matching_event(scope)` keeps existing filters. Position zero is a real position. `Scope.none()` explicitly disables checking; reserve it for unconditional writes.
- `Scope.at_tail(bay_id, Keyword.put(opts, :event_types, types))` returns `{:ok, scope}` or an error; it also accepts stream type, stream ID and source type filters. Do not use a newly sampled tail to protect an earlier decision or use a normalized empty tail to assert absence.
- `event_source: BaySource, event_stream: stream` selects definition routing; declared concurrency dimensions can derive a guard. An explicit scope wins. On otherwise unguarded appends, client `concurrency: [default: :optimistic, check_first_append: true]` checks the routed tail and guards an empty history. The strategy defaults to `:none`; with optimistic strategy alone, empty histories go unchecked. Neither append-time strategy protects an earlier read. A guard derived from declared dimensions does not check an empty source, and because the event then already has a scope `check_first_append` does not apply to it; use `Scope.expecting_no_matching_event(...)` explicitly for the first fact.

## Not supported in this SDK

- No per-stream model declaration, stream-ID-keyed admission or stream-limited passive reducer fold: use an admitted source-keyed projection and explicit stream lookup.
- No separate delivery-description API or enforced validator/handler injection: inspect admission types, read each dependency explicitly in `decide`, and keep display reads out of acceptance logic.
- No owner token, enforced immediate-append ban or middleware early-completion API: keep staging in the deciding process, let only the command owner finish, and wait for its result.
- No validate-only decision commit: an empty event batch succeeds without checking guards. If acceptance must be durable, stage the event recording it.
- No custom strategy callback or source-bound operations handle: construct explicit predicates and pass the source ID to each append.
