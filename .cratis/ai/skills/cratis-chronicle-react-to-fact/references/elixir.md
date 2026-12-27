<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/elixir.md -->
# React to a committed fact in Elixir

## Contents

- Register a typed handler
- Select delivery and replay behavior
- Return derived events
- Work in pages
- Inspect and recover
- React to a change in a view instead
- Not supported in this SDK

## Register a typed handler

Names are illustrative. In the Mix service using `:cratis_chronicle`, define the input contract and a reactor module:

```elixir
defmodule ParcelDispatched do
  use Cratis.Chronicle.Events.EventType, id: "ParcelDispatched"
  schema do
    field :tracking_number, :string
  end
end

defmodule NotifyCarrier do
  use Cratis.Chronicle.Reactors.Reactor, id: "carrier-notices", start_at_tail: true, once_only: true
  @impl true
  def handle(%ParcelDispatched{tracking_number: number}, context) do
    Carrier.notify(number, {context.delivery_id, :dispatch_notice})
  end
end
```

`Carrier.notify/2` is application code: the receiver atomically records the receipt with the notice, returning `:ok` for success (including an existing receipt) or `{:error, reason}` for failure. A retry can occur outside replay. Do not acknowledge before the receiver completes.

Add `{Cratis.Chronicle.Client, connection_string: endpoint, event_store: "shipping", namespace: namespace, event_types: [ParcelDispatched], reactors: [NotifyCarrier]}` to the supervision tree, or discover artifacts with `otp_app: :shipping`. Register derived event types too. A default ID is derived from the full module path (`MyApp.Shipping.Forward` → `"my-app-shipping-forward"`; casing set by `config :cratis_chronicle, :ids`); pin the deployed value with `id:` before deploying to preserve the checkpoint across renames.

## Select delivery and replay behavior

- Omit `start_at_tail` to catch up from the beginning. `true` skips history only on first registration; neither restarting nor explicitly replaying resets the subscription to the tail.
- Omit `once_only` to allow replay. Use `true` for a non-replayable observer or `once_only: [ParcelDispatched]` to skip selected per-event handlers during replay. For alternate replay work define `def handle_replay(%ParcelDispatched{} = event, ctx), do: Archive.record(event, ctx.delivery_id)` **instead of exclusion**. This callback replaces `handle/2` for every non-excluded replayed type; supply clauses for them all. Otherwise `handle/2` sees `ctx.replaying?`.
- Optional `on_replay_begin/0`, `on_replay_end/0`, `on_partition_replay_begin/1` and `on_partition_replay_end/1` signal boundaries (the partition argument identifies the source). Use for notifications, not settlement: exceptions are logged.
- Compatibility delivery upgrades to the handled generation. Set `generation_delivery: :pinned` to bind to the declared generation; do not handle multiple generations of the same type ID in that reactor. Overrides client `event_generation_delivery:`. `ctx.appended_generation` is zero when unknown.
- Read routing and provenance from context: e.g. `ctx.event_source_id`, `ctx.sequence_number`, `ctx.event_stream_id`, `ctx.event_store`, `ctx.namespace`, `ctx.subject`, `ctx.tags`, `ctx.correlation_id`, `ctx.caused_by` and `ctx.causation`. Do not use correlation ID as a delivery receipt.
- `middleware: [Shipping.Trace]` wraps per-event handlers, not batch functions. Implement `@behaviour Cratis.Chronicle.Middleware` and `def call(event, ctx, next), do: next.(event, ctx)` around the tracing work; return the downstream result. Global `config :cratis_chronicle, middleware: [Service.Trace]` wraps reactor-local middleware.
- A handler must answer each delivered batch within the kernel's subscriber timeout, `observers.subscriberTimeout`: configured as 30 seconds unless the kernel sets another value, and 5 seconds on the development kernel image. That is not a guaranteed window: live delivery is also capped at five seconds below the kernel's cluster response timeout, so a live batch can time out sooner than the configured value. When the wait elapses the batch is recorded as a failed partition and retried with backoff, while the handler may still finish its work, so the effect can repeat. Keep handlers fast, keep effects idempotent, and move slow work out of the handler. The option is described in `cratis-chronicle-deploy-kernel` (where installed), `references/kernel-options.md`.

## Return derived events

Return `:ok` for no append, `{:ok, %NoticeQueued{}}` for the triggering source, or `{:ok, [first, second]}` for an ordered append-many. Wrap entries to target other sources (mixed lists normalize bare entries to the original source):

```elixir
alias Cratis.Chronicle.EventSequences.EventForEventSourceId
alias Cratis.Chronicle.Events.ConcurrencyScope

# Inside handle/2, with the target key, expected position and registered events:
{:ok, [queued, %EventForEventSourceId{event_source_id: depot_id, event: assigned,
  event_stream_id: shift_id, concurrency_scope: ConcurrencyScope.for_event_source(position)}]}
```

The multi-source list is one append, not a loop. A wrapper can also carry `event_source_type`, `event_stream_type`, `tags`, `subject`, `occurred`, `causation` and `identity`. Supply a target-specific `concurrency_scope` where the decision depends on its position; conflicting scopes for one source in an append are rejected. Keep return order stable. An arbitrary unrecognized return is not a failure; explicitly return `{:error, reason}` if work did not complete.

## Work in pages

For bulk work, put `@observes` once per event type directly before a named two-argument function. Bind each type to one function only (including `handle/2`). For example, in a separate reactor:

```elixir
alias Cratis.Chronicle.Observers.EventBatch
@observes ParcelDispatched
def index(batch, page) do
  case Search.bulk(EventBatch.events(batch)) do
    :ok -> :ok
    {:busy, source} when page.can_defer? -> EventBatch.defer(batch, source, 500)
    {:invalid, entry_context} -> EventBatch.fail(batch, entry_context, :invalid)
    {:error, reason} -> {:error, reason}
  end
end
```

The enumerable batch contains ordered `{event, context}` pairs for this function; `EventBatch.partitions/1` and `count/1` describe those entries. Return the updated batch after marking outcomes. A source target restarts at its first matching entry; a context target preserves earlier progress. Unsupported deferral records a failure. Raising or returning an error fails all participating partitions. Other functions may see duplicates; there is no ordering across functions and batch functions cannot return derived events.

The context describes the **whole page**: `observer_id`, `event_store`, `namespace`, `event_sequence_id`, `partitions`, `event_count`, `first_sequence_number`, `last_sequence_number`, optional monotonic `deadline`, `can_defer?` and `origin` (`:live`, `:catch_up`, `:replay`, `:retry`, `:unknown`). Use `batch_size: [max_events: 128, max_bytes: 262144, max_delay_milliseconds: 25]` on the reactor for delivery bounds; omitted bounds leave the choice to Chronicle. Do not depend on live pages filling up. Client `max_concurrent_partitions: 4` limits parallel partitions (default 16); one partition remains ordered. `batch_size[:max_concurrency]` is not the reactor parallelism control.

## Inspect and recover

Use `Cratis.Chronicle.Observers.get_all()` to inspect ID, running state, last handled and next positions. Use `Cratis.Chronicle.FailedPartitions.get_for("carrier-notices")` before `Cratis.Chronicle.Observers.retry_partition(NotifyCarrier, source)`. Check the returned outcome, not just transport success. After correcting the cause use `clear_partition_quarantine(NotifyCarrier, source)` or `clear_observer_quarantine(NotifyCarrier)` on `Observers` for the corresponding quarantine. `Observers.fast_forward("carrier-notices")` deliberately skips pending events; it is not a retry. For every outcome value, removing an observer whose code is gone, and stopping or resuming jobs, see [Recover, skip and remove](elixir-recovery.md).

## React to a change in a view instead

Use `Cratis.Chronicle.ReadModels.Reactor, model: DepotStatus, id: "depot-cache"` with `use` in the watcher module; register it in client `read_model_reactors: [DepotCache]`. Override `event_sequence_id:` only for a model outside the event log. Implement optional `on_added(model, changeset)` / `on_modified(model, changeset)` for post-change state and `on_removed(key, changeset)` for removal. Return `:ok`; exceptions are logged and consumption continues. This watches live changes, not durable history.

## Not supported in this SDK

- No fact-reactor sequence or external source-store selector, registration tags, tag/source-type/stream-type subscription filters or reactor-wide output stream ID. Observe the connected store's event log; match event structs in `handle/2` clauses, inspect context for additional predicates, and route outputs individually.
- No dynamic typed subscription builder, raw delegate/unregister pair, handler activation scope or injected read-model/key resolver. Register a module, call application services explicitly and query related state by its actual key.
- No separate replay-only type declaration: register the type, explicitly do nothing on live delivery, and implement `handle_replay/2`.
- No ordered collection of independently named guards on returned events. Use supported per-source scopes only when equivalent; otherwise delegate the guarded decision to a capable service.
- No automatic output effect epoch, custom return interpreter, Arc command return contract or occurrence reactor. Use explicit, receipted application work rather than returning an arbitrary value or inventing a domain fact.
- No per-reactor subscription waiter or reactor replay request on `Observers`, and `get_all` reports running state and progress but not whether a client is subscribed, so polling it cannot prove readiness. In a live-only test against a real kernel, have an operator confirm the subscription in the scoped store and namespace (for example `cratis chronicle observers show carrier-notices`, see `cratis-chronicle-cli-operations` where installed) before appending. With the in-memory test client, append and then call `Cratis.Chronicle.Testing.wait_for_observers(client)`, which returns `:ok` or `{:error, failures}` once every reactor has processed the appends. Perform an authorized replay or other repair through `cratis-chronicle-cli-operations` (where installed). For durable change detection use recorded facts rather than relying on live view callbacks.
