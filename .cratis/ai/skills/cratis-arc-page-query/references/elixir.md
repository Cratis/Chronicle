<!-- cratis-ai-managed: skills/cratis-arc-page-query/references/elixir.md -->
# Page an Arc collection query in Elixir

## Default: let MongoDB count and window

Names are illustrative. In an existing Arc application, add `:cratis_arc_mongodb` to the Mix dependencies. Configure the connection on the Arc application and start the adapter after it, before the endpoint:

```elixir
# runtime.exs
config :dispatch, Dispatch.Arc,
  mongodb: [server: System.fetch_env!("MONGODB_URL"), database: "dispatch"]

# application supervision tree
children = [Dispatch.Arc, {Cratis.Arc.MongoDB, application: Dispatch.Arc}, Dispatch.Endpoint]
```

Use an existing registered read model backed by a struct using `Cratis.Arc.MongoDB.Document`. In its `use Cratis.Arc.ReadModel, model: Dispatch.Ticket` module, keep the existing authorization. Suppose authorized operators may see all pending tickets in their tenant. Allow only the unique `id` order, and reject unbounded reads *before* touching the collection:

```elixir
alias Cratis.Arc.{MongoDB, Validation}
alias Dispatch.Ticket

query :pending, many: true do
  pending_page(ctx)
end

defp pending_page(ctx) do
  if ctx.query[:page_size] in 1..100 and ctx.query[:sort_by] in [nil, "id"] do
    {:ok, MongoDB.page({ctx, Ticket}, %{state: "pending"}, sort: [id: :asc])}
  else
    {:error, Validation.error("Choose a size from 1 to 100 and sort by id.")}
  end
end
```

`{ctx, Ticket}` selects the tenant database **and** supplies `ctx.query`. Passing a resolved collection instead loses the request controls. The optional filter defaults to all documents. The helper counts the filter, then finds documents with that filter, sorting before skip/limit. These separate reads aren't a snapshot. A recognized camelCase document field replaces the whole `:sort` fallback, even its tie-breaker; an absent or unknown field uses the fallback. Without either, no order is specified.

`ctx.query[:page]` is zero-based; `:page_size` controls the limit, `:sort_by` the public field and `:sort_direction` the direction atom. The helper defaults to page zero and no limit; zero or omitted size returns every match. If the service rather than the caller owns the window, `MongoDB.page({ctx, Ticket}, filter, page: index, page_size: size)` overrides those two controls, not sorting.

## Request and result

Append `?page=1&pageSize=2&sortBy=id&sortDirection=asc` to the query's GET route. GET control names are case-insensitive and reserved, not arguments. Equivalent QUERY JSON:

```json
{"arguments":{},"paging":{"page":1,"pageSize":2},"sorting":{"field":"id","direction":"asc"}}
```

GET and QUERY accept nonnegative integers or their string forms for page and size. Direction defaults to ascending; `asc`/`ascending` and `desc`/`descending` are case-insensitive. Invalid numbers or directions fail the HTTP request with 400 rather than selecting a default page.

With three pending tickets, a fourth closed ticket, and unchanged data, expect only the last pending ID in `data` and `paging: {"page":1,"size":2,"totalItems":3,"totalPages":2}`. Beyond the last page, data is empty but the count remains three. `size` is the requested window, not the delivered length. For unpaged results with size zero, `totalPages` is zero.

## Other sources and live pages

- **Another repository owns count, order and window:** return `{:ok, %Cratis.Arc.Page{items: rows, total: match_count, page: index, size: limit}}`. Arc trusts these values without re-sorting or re-slicing. If the total shrinks on the last page, count before applying the window.
- **Small bounded in-memory selection:** in a many-result query return `{:ok, matching_tickets}` with the full authorized list of structs. Arc counts it, sorts by a recognized top-level model field (unwrapping a field with `value` for comparison), then drops and takes. Unknown or omitted sort preserves input order; supply a stable list to begin with. A missing or zero size returns it all with page and size zero.
- **Live MongoDB page:** use `observe :live_pending, many: true, watch: [MongoDB.watch(Ticket)] do pending_page(ctx) end` in the same module. Change streams require a replica set or sharded cluster. The subscription reruns the query with its original options; count and window refresh together in the result. Watch each collection affecting membership. Subscribe with new controls when navigating. In a LiveView a paged or sorted live query goes through `assign_observable`; `stream_observable` sends a whole result again for these, because position matters.
- **Generated client:** on the generated collection proxy call `useWithPaging` or `useSuspenseWithPaging` with initial size, arguments if declared, and optional sorting. Use the returned sorting, page and size setters; ordinary queries also return a perform function. These are React controls, not Elixir handler calls.

## Not supported in this SDK

- Pluggable query source renderers or automatic paging of arbitrary enumerables: materialize only a small bounded list, or adapt the provider in the handler and return `Cratis.Arc.Page`.
- Automatic strict sort allowlists, unique tie-breakers and maximum page sizes: validate the controls in the handler; implement a provider-defined order when nonunique requested fields need a secondary key.
