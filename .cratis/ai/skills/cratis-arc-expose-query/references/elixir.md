<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/elixir.md -->
# Expose an Arc query in Elixir

## Declare and mount a lookup

Names below are illustrative. With `:cratis_arc` in the Mix project, declare an Arc application, start `Parking.Arc` in the supervision tree after the Chronicle client, and mount `plug Cratis.Arc.Plug, application: Parking.Arc` before the router's catch-all. Chronicle is needed only for Chronicle-backed reads.

```elixir
defmodule Parking.Arc do
  use Cratis.Arc.Application, otp_app: :parking
end

defmodule Parking.Permits.Listing.Queries do
  use Cratis.Arc.ReadModel, model: Parking.Permit
  alias Parking.Permit

  authorize roles: ["inspector"]

  @doc "Find a permit in the caller's tenant."
  query :by_id, params: [id: :uuid], many: false do
    if is_nil(id) do
      {:error, Cratis.Arc.Validation.error("Expected a permit id", [:id])}
    else
      case Cratis.Chronicle.read_model(Permit, id, ctx.chronicle) do
        {:ok, permit} -> {:ok, permit}
        {:error, _reason} -> raise "Permit lookup failed"
      end
    end
  end
end
```

Arc scans the OTP application's artifacts; configure `artifacts: [Parking.Permits.Listing.Queries]` for an explicit set instead. `query name, opts do ... end` defines `name(args, ctx)`; the block binds `args`, `ctx` and each declared param by name, and returns `{:ok, value}`, `{:error, results}` or the value. One clause is defined, so branch with `case` or `if` inside. `model:` names the returned struct; the proxy reads field types from the model's Chronicle `schema`. Use `id: "permit-register"` for a stable read-model identity, not the key of an individual row. Use `consumes: [Parking.PermitIssued]` for event-model metadata when the consumed event cannot be inferred. `@moduledoc` and `@doc` supply model and query summaries.

`GET /api/permits/listing/by-id?id=…` uses the namespace, not the leaf module name. Match host and proxy `route_prefix` (default `"api"`) and `segments_to_skip` (default `1`). To preserve an existing URL, `query :by_id, route: "/permits/find", ...` replaces the **entire** route. Keep routes unique. `http_method: :query` (or `:get`) sets client preference, not a server restriction. Allow QUERY through proxies and CORS when using it.

## Arguments and access

- `params: [zone: {:string, optional: true}]` binds the omitted argument as `nil`. Wire names are camelCase, matched case-insensitively; only declared parameters reach the function, with atom keys. Required means the key must be present, not non-null. Missing required keys and malformed non-null values produce `malformedRequest` before the read. Apply domain defaults and reject inappropriate nulls in the function.
- `params: [user_id: {:caller_identity, :id}]` fills the parameter from the principal's `sub` (`:user_name` uses `preferred_username`), never from the request. It is left out of proxies, and an unidentified caller gets 403.
- Primitive types: `:string`, `:integer`, `:float`, `:boolean`, `:uuid`, `:date`, `:datetime`, `:map`. Structured types include Chronicle concepts, schema modules, `{:enum, values}`, `{:one_of, modules}` and `{:list, type}`. Wrap tuple types with their options (even an empty list): `params: [zones: {{:list, :string}, []}, constraints: :map]`. Use QUERY JSON `{"arguments":{"zones":["A","B"],"constraints":{"covered":true}}` for arrays and objects, not comma-separated strings. Whitelist map keys before using them as predicates.
- Availability runs first: `available for: "Plus"` gates the module; `available: [for: "Plus"]` gates a particular query. Configure the application's availability definitions to match. Authorization is separate: `authorize :authenticated`, `authorize roles: ["inspector"]`, or `authorize policy: :inspect_permits` with a registered policy. `allow_anonymous()` permits public reads; per-query `authorize:` or `allow_anonymous: true` replaces module authorization.
- Application `filters: [Parking.InspectionFilter]` run after authorization, before binding. Implement `Cratis.Arc.Filter.on_query(ctx, descriptor, query)` returning `:ok`, `{:unauthorized, reason}` or `{:error, results}`. A filter admits the operation; it does not narrow rows. Constrain storage by `ctx.principal` and `ctx.tenant` **before** counting or returning records. Use server-authenticated tenancy, not a caller-chosen partition as proof of access.
- Call application services directly. `ctx.chronicle` carries configured client and namespace, `ctx.query` carries paging/sorting, `ctx.correlation_id` supports tracing, and `Cratis.Arc.Context.expired?(ctx)` checks a deadline when provided.

## Results and in-process execution

- `many: false`: `{:ok, permit}` or `{:ok, nil}` for a legitimate miss. A successful nil omits wire `data`; do not translate storage failure into a miss.
- Collection is the default (`query :all do ... end`): `{:ok, permits}`. `Cratis.Chronicle.all(Parking.Permit, ctx.chronicle)` asks the kernel for every instance of a materialized read model, with no filter, sort or page: use it only for a small bounded collection and handle storage errors separately. For a list the caller filters, sorts or pages, or that must be observed, read the collection with `Cratis.Arc.MongoDB` (`cratis-arc-connect-storage` where installed).
- GET reserves `page`, `pageSize`, `sortBy`, `sortDirection` case-insensitively. QUERY uses e.g. `{"paging":{"page":0,"pageSize":20},"sorting":{"field":"id","direction":"desc"},"arguments":{}}`. Arc sorts a returned list before paging, zero-based. For large collections use `ctx.query` to sort/page in storage, then `{:ok, %Cratis.Arc.Page{items: items, total: filtered_count, page: page, size: size}}`; Arc does not page those items twice. See `cratis-arc-page-query` (where installed).
- Return `{:error, validation_result}` or `{:error, results}` for business validation, `{:retryable, reason}` for temporary unavailability. Unexpected exceptions become failed envelopes; do not expose sensitive details.

```elixir
result = Cratis.Arc.query(Parking.Arc, Parking.Permits.Listing.Queries, :by_id,
  %{id: permit_id}, principal: inspector, tenant: tenant)
case Cratis.Arc.QueryResult.status(result) do
  200 -> {:ok, result.data}
  status -> {:error, status, result.correlation_id}
end
```

This runs the pipeline, unlike calling `by_id/2` directly. `success?/1` and `to_wire/1` on `Cratis.Arc.QueryResult` inspect success and the transport envelope. Distinguish 403 denial, 400 validation, 503 retryable failure, 202 not ready and 500 execution failure. An authentication failure may answer 401 before execution.

## Live delivery

Replace `query` with `observe` for a query that should be run again. For example, `observe :by_id, params: [id: :uuid], many: false, watch: [Parking.Permit]` re-reads the same tenant-scoped lookup on a Chronicle model change. Watch every dependency of a joined result. With the MongoDB integration, `watch: [Cratis.Arc.MongoDB.watch(Parking.Permit)]` observes collection changes (requires a replica set or sharded cluster).

For an application-owned source use `observe :permits, topics: ["permits"]`; after a change call `Cratis.Arc.Notifier.notify(Parking.Arc, "permits")`. This is node-local: relay the notification to each serving node. For a custom watcher use `watch: [{Parking.ZoneWatch, :permits}]`. Implement `Cratis.Arc.Watch`: `subscribe(target, ctx, owner)` arranges tenant-aware notifications `send(owner, {:arc_notify, target})` and returns `{:ok, handle}`; `unsubscribe(handle)` releases resources. Neither mechanism pushes replacement rows: the subscription executes the query initially and debounces subsequent invalidations by 25 ms. The temporary process monitors its owner and releases watches on termination; clients reconnect after failure.

A plain GET executes once. `Accept: text/event-stream` or a WebSocket upgrade on the route opens a dedicated stream. Multiplex with `/.cratis/queries/ws` (`Subscribe` / `Unsubscribe` messages) or open `/.cratis/queries/sse` and POST to its `/subscribe` and `/unsubscribe` companions with `connectionId`, `queryId`, `revision` and, for subscribe, `request`. Use cookies for browser transports that cannot set headers. Hub keep-alive is fixed at 10 seconds.

For lists the default hub mode includes snapshot and change set. `transferMode: "full"` sends snapshots only. `"delta"` starts with a snapshot; subsequent unordered, unpaged results with stable `id` fields send only `added`, `replaced`, `removed`. Ordered/paged results retain snapshots; unidentified items cannot be matched as replacements. Single items remain snapshots.

### Consume from a Phoenix LiveView

A LiveView reads queries in process. Add `use Cratis.Arc.LiveView, application: Parking.Arc` and, in `mount`, call `assign_observable(socket, :permit, Parking.Permits.Listing.Queries, :by_id, %{id: id})` for the `observe` version of `by_id`, or `assign_query` with the same arguments for a one-shot read.

- Arc attaches the hook that applies updates. Before the socket connects the call is a one-shot read, and once connected it subscribes. Write no `connected?` branch, PubSub subscription or `handle_info` for query updates. The `{:arc_notify, target}` messages above go to Arc's subscription process, not to the LiveView.
- The data goes to the key, and the full `Cratis.Arc.QueryResult` goes to `:<key>_result` (here `:permit_result`). A failed or denied query still assigns `[]`, or `nil` for `many: false`. Decide denial or failure from the result assign (`Cratis.Arc.QueryResult.success?/1` and the result's `authorized?` and `authorization_failure_reason` fields), never from empty data.
- The caller and tenant come from the socket assigns (for `assign_observable`, captured at subscription; see the LiveView reference for identity or tenant changes).
- `assign_observable` replaces the whole list on each change. For a long or busy list use `stream_observable(socket, :permits, Queries, :all, %{}, key: :id)` instead: it fills a Phoenix stream and then sends the browser only the items that were added, changed or removed, whichever store the query reads. The query must return a list, unsorted and unpaged by the caller; see the LiveView reference.

For forms, identity, tenant changes and availability, read the LiveView binding reference (`references/elixir-liveview.md`) in the `cratis-arc-invoke-command` (where installed) skill.

## Not supported in this SDK

- No custom verb-specific request reader, separate low-level query definition or automatic controller discovery. Use the typed declaration; for a different HTTP contract use a separate Plug route without assuming proxy or pipeline parity.
- No declarative parameter defaults, presence wrapper, injected query validator or automatic row narrowing. Use explicit discriminator arguments if omission matters, validate in the handler and apply access predicates in storage.
- No custom result renderer, per-item interceptor or delivery guard with suppress/terminate outcomes. Return a counted page or authorized, already-transformed DTOs. Re-evaluate access on reads; if revocation must be guaranteed between notifications, do not expose that stream without a separate enforcement mechanism.
- No pending value-producing query source, first-emission wait/timeout, or calendar scheduling DSL. Return a current snapshot, have a supervised scheduler notify a topic at boundaries, or retry a snapshot through application logic.
- No Arc query-health feed or public hub knobs for origins, WebSocket enablement, timeouts, connection/subscription quotas or frame/queue budgets. Monitor query telemetry and enforce transport limits at the host/ingress; if per-subscription limits are required, enforce them before offering the hub.
