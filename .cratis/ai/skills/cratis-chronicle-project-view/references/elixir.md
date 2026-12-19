<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/elixir.md -->
# Project an Elixir read model

Names are illustrative. With `:cratis_chronicle` in the Mix application, supervise `{Cratis.Chronicle.Client, connection_string: System.fetch_env!("CHRONICLE_URL"), event_store: "Dispatch", otp_app: :dispatch}` against a running kernel. Discovery picks up the app's event types and models; for explicit registration use `event_types: [RouteOpened, StopVisited, RouteClosed]` and `read_models: [Route]` instead of discovery.

```elixir
defmodule Route do
  use Cratis.Chronicle.ReadModels.ReadModel

  schema do
    field :id, :string
    field :driver, :string
    field :visits, :integer
  end

  @impl true
  def define(projection) do
    projection
    |> from(RouteOpened, set: [id: :event_source_id, driver: :driver])
    |> from(StopVisited, count: :visits)
    |> removed_with(RouteClosed)
  end
end
```

Append registered events on the same route source. After `Cratis.Chronicle.Projections.wait_for(Route, position)` succeeds, `Cratis.Chronicle.read_model(Route, route_id)` returns `{:ok, %Route{}}` after opening and `{:ok, nil}` after closing. Handle `{:error, reason}` separately. Keys default to event source ID; sequence defaults to `"event-log"`. The module's final name segment supplies the ID; specify `id: "RouteStatus"` before renaming. Field defaults (`default:` or the type's own) seed initial state. `event_sequence: "dispatch-inbox"` selects the one sequence the model reads; same-typed events in other sequences are ignored, so append every event type the model maps with exactly that id as `event_sequence_id:`. `passive: true` folds on demand rather than persisting (keep source-ID keys); `not_rewindable: true` marks the definition non-rewindable, not replay-proof. For active models the client `default_sink_type_id:` defaults to MongoDB; use `:sql` with a configured SQL sink or `:in_memory` for tests.

- [Mappings, keys and children](elixir-mappings.md)
- [Graph projections and views](elixir-graphs.md)
- [Reading and operating](elixir-reading.md)

Declare one read model per purpose: it answers one question for one consumer and has only the fields something reads; a second consumer that needs other fields gets a second model. Prefer a projection to a reducer, declared where the model is (each `schema` field says where its value comes from), and keep facts in the model, not words: turn a status or a time into text where it is read so it can be translated. To filter, sort, page or watch a model's rows, read its collection with `Cratis.Arc.MongoDB` (`cratis-arc-connect-storage` where installed); `Cratis.Chronicle.read_model/3` is for one key and `Cratis.Chronicle.all/2` for a small bounded set.

## Variants

`WorkItem` is an identity module, not a separate registered view. Append the registered events below under one work item source ID. Verify the deployed kernel maps `$eventSourceId` correctly for a full variant transition; client registration alone does not prove it.

```elixir
defmodule WorkItem do
end

defmodule BacklogItem do
  use Cratis.Chronicle.ReadModels.ReadModel

  schema do
    field :id, :string
    field :title, :string
  end

  @impl true
  def define(projection) do
    projection
    |> variant_of(WorkItem, key: :id)
    |> enters_on(IssueCreated)
    |> from(IssueCreated, set: [id: :event_source_id, title: :title])
  end
end

defmodule PullRequestItem do
  use Cratis.Chronicle.ReadModels.ReadModel

  schema do
    field :id, :string
    field :title, :string
    field :pull_request_url, :string
    field :build_status, :string
  end

  @impl true
  def define(projection) do
    projection
    |> variant_of(WorkItem, key: :id)
    |> enters_on(PullRequestCreated)
    |> from(PullRequestCreated, set: [id: :event_source_id, pull_request_url: :pull_request_url])
    |> from(BuildCompleted, set: [build_status: :build_status])
  end
end

defmodule WorkItemTitleHandler do
  use Cratis.Chronicle.Projections.GlobalHandler, identity: WorkItem

  @impl true
  def define(handler), do: handler |> from(TitleChanged, set: [title: :title])
end
```

For a declarative projection, keep only the `schema` and `use Cratis.Chronicle.ReadModels.ReadModel` on each model. Move each `define/1` unchanged to its own module beginning with `use Cratis.Chronicle.Projections.Projection, model: BacklogItem` or `model: PullRequestItem`. Do not register both builders for the same model. Both forms accept `variant_of/3` and `enters_on/2,3`; use `enters_on(Event, key: :work_item_id)` only when the entrant uses that event field rather than the source ID. Register the selected builders and `global_handlers: [WorkItemTitleHandler]` or discover them with `otp_app:`. The shared title mapping must target a field present on both variants.

`BuildCompleted` is update-only because it isn't an entry event. In ExUnit with a disposable kernel namespace, append it before `PullRequestCreated` and wait for delivery; assert no `PullRequestItem` appears. Append the entry event and a second build with a different status on the same source; assert only the second status is visible on the pull request variant.

Use `projections: [BacklogProjection, PullRequestProjection]` for explicitly registered separate mappings and `read_models:` for their model modules.

## Not supported in this SDK

- No projection tags, pinned projection delivery, custom container, per-projection sink, index declarations or query-only field annotation: use stable IDs, compatibility delivery and client sink settings; manage indexes in the sink and enrich query DTOs outside the projection.
- No typed projection output to an event sequence or stream-scoped passive declaration: use a reactor for intentional event emission or keep a source-keyed passive model. Stream options on a lookup do not declare a projection's stream scope.
- No sequence-wide wildcard macro: enumerate input types. No singleton nested scope, scalar/payload child insertion or polymorphic child discriminator DSL: map identified child fields explicitly or use a reducer.
- The serialized state a reducer returns must fit within a client guard, 4 MiB by default: a reducer whose state is larger reports the reduction as failed. Configure the guard with `config :cratis_chronicle, max_payload_bytes: ...`; raise it only when the kernel accepts larger messages. A projection is materialized in the kernel and its state does not pass through this guard. A child collection that can grow without bound does not belong in one document: give each child its own read model instance.
- No graph collection-expansion macro or typed traversal execution: feed individual relationship events and query through the graph-owning service.
- No public fold event-count result, external batch release helper, materialized-window reactor mode or projection replay command: use the returned position for diagnostics, SDK reads for protected values, observe a page for window updates, and to replay run `cratis chronicle observers replay <observer-id>` (the observer id is the projection id; see `cratis-chronicle-cli-operations` where installed).
