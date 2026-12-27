<!-- cratis-ai-managed: skills/cratis-chronicle-reduce-state/references/elixir.md -->
# Fold events into an Elixir struct

## Declare and register the fold

In a Mix application using `:cratis_chronicle`, declare event structs and a read-model struct. Names here are illustrative. This fold remembers a slot's earliest recorded arrival, not the arrival most recently appended.

```elixir
defmodule ArrivalRecorded do
  use Cratis.Chronicle.Events.EventType, id: "arrival-recorded"
  schema do
    field :minute, :integer
  end
end

defmodule FirstArrival do
  use Cratis.Chronicle.ReadModels.ReadModel, id: "first-arrival"
  schema do
    field :id, :string
    field :minute, :integer
  end
end

defmodule EarliestArrival do
  use Cratis.Chronicle.Reducers.Reducer, model: FirstArrival, id: "earliest-arrival"
  @impl true
  def reduce(%ArrivalRecorded{minute: m}, nil, ctx) when is_integer(m),
    do: %FirstArrival{id: ctx.event_source_id, minute: m}

  def reduce(%ArrivalRecorded{minute: m}, current, _) when is_integer(m),
    do: if(m < current.minute, do: %{current | minute: m}, else: current)
end
```

Add `reduce/3` clauses matching other event structs; the handled types are read from each clause's `%Event{}` pattern, and a catch-all `_event` clause folds nothing. Return the whole model, not `{:ok, model}`; return the previous struct for a deliberate no-op. Returning `nil` from `reduce/3` removes the stored instance for that source, and the next event for it arrives with `nil` state. Raise for unexpected input rather than returning an error tuple from `reduce/3`. The `EventContext` also carries `sequence_number`, `occurred`, `caused_by`, `causation`, `correlation_id`, `tags` and `observation_state`; use recorded values, not process state or the clock. The model ID derives from the last module segment and the reducer ID from the full module path, kebab-cased by default (`mix chronicle.ids` lists them); pin `id:` before deploying.

Add this child to the application supervisor, with the project's OTP application and store:

```elixir
{Cratis.Chronicle.Client, connection_string: System.fetch_env!("CHRONICLE_CONNECTION_STRING"),
 event_store: "transit", otp_app: :transit}
```

Without `otp_app:` discovery scans loaded modules. To avoid discovery use client options `discover: false, event_types: [ArrivalRecorded], read_models: [FirstArrival], reducers: [EarliestArrival]`. The client registers the model and starts its reducer worker. Append minutes 20, 15, 25 for one slot: after catch-up, `Cratis.Chronicle.ReadModels.get(FirstArrival, slot_id)` should return `{:ok, %FirstArrival{minute: 15}}`. An absent instance gives `{:ok, nil}`; another source starts separately.

## Optional reducer settings

- **Inactive:** `active: false` stops maintenance only (default active). Reducer models register with the default sink, so `ReadModels.get_instance_by_id(FirstArrival, slot_id)` then returns the stored instance (usually none), not an on-demand fold. The model's `passive: true` projection option is not a reducer switch.
- **Bounded history:** `Cratis.Chronicle.ReadModels.get_instances(FirstArrival, event_count: 100)` (alias `all`) reconstructs instances across keys using at most 100 events, unlimited if omitted. This is not a time bound or a limit on result rows.
- **Generation:** set `generation_delivery: :pinned` on the reducer only when it needs the subscribed generation. Compatibility delivery is the default; the client option `event_generation_delivery: :pinned` sets the default for reducers without an override. Do not subscribe to two generations of one ID in pinned mode. `ctx.appended_generation` identifies the original generation (0 means unknown).
- **Middleware:** add `middleware: [Transit.MeasureFold]` on the reducer for per-event instrumentation. Implement `Cratis.Chronicle.Middleware.call/3` in that module as `def call(event, ctx, next), do: next.(event, ctx)` with instrumentation around the call. Application-wide `config :cratis_chronicle, middleware: [Transit.Trace]` runs outside module middleware. Preserve the returned model.
- **Replay notifications:** implement only the callbacks needed, e.g. `def on_partition_replay_end(slot_id), do: Logger.info("Replayed #{slot_id}")` with `require Logger`. Its counterpart is `on_partition_replay_begin/1`; whole-reducer callbacks are `on_replay_begin/0` and `on_replay_end/0`. Exceptions are logged, not reported as fold failures.

## Batch alternative

Instead of `reduce/3` clauses, declare one public three-argument batch function. Stack `@observes` immediately before it for every handled type. Mixing forms or defining two batch functions is rejected. For example, with a registered `SlotCleared` event, this fold removes state and permits a later arrival to recreate it:

```elixir
@observes ArrivalRecorded
@observes SlotCleared
def fold(batch, current, _page) do
  Enum.reduce(batch, current, fn
    {%SlotCleared{}, _}, _ -> nil
    {%ArrivalRecorded{minute: m}, ctx}, nil when is_integer(m) ->
      %FirstArrival{id: ctx.event_source_id, minute: m}
    {%ArrivalRecorded{minute: m}, _}, prior when is_integer(m) ->
      %{prior | minute: min(m, prior.minute)}
  end)
end
```

Each invocation gets one source's ordered `{event, context}` entries. The enclosing `BatchContext` describes the whole page: `observer_id`, `event_store`, `namespace`, `event_sequence_id`, `partitions`, `event_count`, `first_sequence_number`, `last_sequence_number`, `origin` (`:live`, `:catch_up`, `:replay`, `:retry`, `:unknown`), `deadline` (monotonic milliseconds or `nil`) and `can_defer?`. Do not use page position as event position.

Return `{:error, reason}` or raise to fail the source. To locate the failure return `Cratis.Chronicle.Observers.EventBatch.fail(batch, event_ctx, reason)`; the target can also be a partition ID in this batch. For temporary problems only, when `page.can_defer?`, return `{:defer, 500}` or `EventBatch.defer(batch, event_ctx, 500)` with the same target choices and delay in milliseconds. Return the **updated batch**, not the tentative model; a failed or deferred partition writes no state.

To bound delivery, add `batch_size: [max_events: 128, max_bytes: 262144, max_delay_milliseconds: 25, max_concurrency: 4]` to the reducer. `max_delay_milliseconds` is only a hint: it is accepted but not currently enforced, so do not rely on it for latency or throughput. Omitted page limits send zero (no client override); in-page concurrency defaults to `System.schedulers_online()` and must be positive. Separately, client option `max_concurrent_partitions: 4` bounds concurrent partition work per worker (default 16); one partition's batches stay ordered.

## Inspect and recover

With `alias Cratis.Chronicle.{Observers, FailedPartitions}`, use `Observers.get_all()` to locate the ID and compare `running_state` and `last_handled_event_sequence_number` with the target append. Inspect `FailedPartitions.get_for("earliest-arrival")` before retrying. After fixing the cause, `Observers.retry_partition(EarliestArrival, slot_id)` targets only that source. Clear a reported quarantine explicitly with `Observers.clear_partition_quarantine(EarliestArrival, slot_id)` or `Observers.clear_observer_quarantine(EarliestArrival)` as appropriate. `:accepted` is not completion; check the job and progress. `Observers.fast_forward("earliest-arrival")` skips pending history without repairing existing state.

## Not supported in this SDK

- On-demand (passive) reducer reads through `ReadModels`: keep the reducer active and read the stored instance, or fold an inactive one with `DecisionReads.get/2` in a unit of work or `DecisionReads.get_detached/2` outside one.
- Model-owned reducer discovery or instance activation: use a separate reducer module; use middleware for instrumentation.
- Reducer sequence selection or foreign-store inbox routing: register against the owning store's event log or use an SDK with reducer routing. A query's `event_sequence_id:` does not retarget the reducer.
- Reducer labels and server-side tag, source-type or stream-type filters: registration sends empty tags and filters. Subscribe to distinct event types where possible; a context guard may preserve state but does not narrow delivery.
- Reducer definition-version option, replay command or dedicated checkpoint wait helper: use observer operations (see `cratis-chronicle-inspect-observer`) for a rebuild and poll status with a timeout. Fast-forward is not replay.
