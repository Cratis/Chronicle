<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/references/elixir.md -->
# Bind an Elixir query to MongoDB

## Contents

- Read a Chronicle read model from MongoDB
- Match the writer's document
- Resolve and query in scope
- Change application-owned documents only
- Observe changes
- Override placement only when necessary
- Test against a real server
- Not supported in this SDK

Add `:cratis_arc_mongodb` to the host's Mix dependencies. Chronicle is not required. Names below are illustrative. Configure the Arc application in `config/runtime.exs` and start the MongoDB child **after** the Arc application, before the endpoint:

```elixir
config :dispatch, Dispatch.Arc,
  mongodb: [server: System.fetch_env!("MONGODB_URL"), database: "dispatch", naming_policy: :camel_case]

# In the supervision tree:
children = [Dispatch.Arc, {Cratis.Arc.MongoDB, application: Dispatch.Arc}, Dispatch.Endpoint]
```

Both `server` and `database` are required. The integration owns the clients, sharing a pool per server and identity (`pool_size: 5` by default). Leave `direct_connection` unset for URI-controlled topology; use `direct_connection: true` only to target one server deliberately. The default tenant uses `dispatch`, tenant `north` uses `dispatch+north`. Resolve inside the authorized request; database naming is not authorization.

## Read a Chronicle read model from MongoDB

Default for any list, filter, sort or page over a Chronicle read model: read the materialized collection with `Cratis.Arc.MongoDB`, not `Cratis.Chronicle.all/2`. The kernel's read-model service returns one instance by key or every instance; it cannot filter, sort or page, and has no change feed. Chronicle remains the only writer: change the read model by appending an event, never with `insert`/`update` here. A command that must see its own write reads the event stream, because the projection is asynchronous.

```elixir
# config/runtime.exs: the event store name is the database
config :dispatch, Dispatch.Arc,
  mongodb: [server: System.fetch_env!("MONGODB_URL"), database: "dispatch"]

# The Chronicle read model is the document: no second struct, no collection: option.
defmodule Dispatch.Parcels.Listing.Parcel do
  use Cratis.Chronicle.ReadModels.ReadModel, id: "parcel-listing"
  # from_event ..., schema do field ... end
end

defmodule Dispatch.Parcels.Listing.Queries do
  use Cratis.Arc.ReadModel, model: Dispatch.Parcels.Listing.Parcel
  alias Cratis.Arc.MongoDB, as: DB
  alias Dispatch.Parcels.Listing.Parcel

  observe :observe_parcels, many: true, watch: [DB.watch(Parcel)] do
    {:ok, DB.all({ctx, Parcel}, sort: [name: :asc])}
  end
end
```

- The kernel writes the default tenant's read models to the database named for the event store and a named tenant's to `<event store>+<tenant>`; Arc resolves the same names from `database:` and the tenant of the context. Set `database:` to the event store name.
- The collection is the read model's id, and members keep the names the read model declares (`registered_at`), so leave `naming_policy` at its default. Members Chronicle adds for itself (`__subject` and similar) are ignored. A datetime arrives as a string with an offset and is read as a `DateTime`.
- Give the client `{Cratis.Arc.MongoDB, application: Dispatch.Arc}` after the Arc application. Change streams need a replica set.
- Observation is a collection-level signal: the query re-runs, and a LiveView shows only what changed through `stream_observable/6` (see `cratis-arc-invoke-command`).
- Done when a list query returns the seeded rows for the default tenant and, with a tenant header, the other tenant's. Recovery when it is empty: compare `Cratis.Arc.MongoDB.locate({ctx, Parcel})` with the database and collection the kernel wrote (`mongosh`), and fix `database:` before anything else.

## Match the writer's document

```elixir
defmodule Dispatch.Parcel do
  use Cratis.Arc.MongoDB.Document,
    collection: "shipments", id: :tracking_id,
    types: [tracking_id: :uuid, shipped_on: :date, checkpoints: {:list, :string}]
  defstruct tracking_id: nil, shipped_on: nil, checkpoints: [], depot_code: ""
end
```

A plain struct also works. By default `:id` maps to `_id`, the collection is the plural of the type name (`Parcel` is `Parcels`, `Family` is `Families`, as in Arc on .NET), and the naming policy is `:none`. `:camel_case` maps `depot_code` to `depotCode` and names the collection `parcels`; `:snake_case` is also available. A Chronicle read model's collection is its id. For the singular, set `naming_policy: {:camel_case, pluralize: false}`. For other conventions set `naming_policy: Dispatch.Names`, implementing `Cratis.Arc.MongoDB.NamingPolicy` callbacks `property_name/1` and `collection_name/1`. Use `collection:` for an exceptional physical name.

Make an id with `Cratis.Arc.new_id/0` (random) or `Cratis.Arc.new_id(:v7)` (time-ordered, so a collection keyed by it stays compact and ids sort by creation); both are stored as the standard UUID representation. Use `types:` where defaults do not describe the stored representation: `:string`, `:integer`, `:float`, `:boolean` for scalars; `:uuid` for BSON subtype 4; `:object_id` for a 24-hex-character ID; `:datetime` for UTC milliseconds; `:date` for noon UTC. `:map` and nested struct modules are embedded documents, concept modules store their wrapped primitive, and `{:list, type}` stores an array. Give lists `[]` defaults. Reads ignore unknown fields and retain struct defaults for absent fields.

## Resolve and query in scope

```elixir
alias Cratis.Arc.MongoDB, as: DB
alias Dispatch.Parcel
scope = {ctx, Parcel}
filter = %{depot_code: admitted_depot}
DB.locate(scope)                       # {database, collection}; compare with writer
DB.database(ctx)                       # tenant database
DB.find(scope, filter, sort: [shipped_on: :desc], skip: 5, limit: 10)
DB.find_one(scope, filter)
DB.find_by_id(scope, tracking_id)       # struct or nil; not a row authorization check
DB.count(scope, filter)
DB.page(scope, filter, page_size: 25)
```

`DB.all(scope, limit: 10)` reads without a predicate; use only when all tenant rows are admitted. Atom filter keys are checked struct fields with typed values; unknown fields raise. String keys are raw Mongo names, operators or dotted paths. For driver operations resolve `c = DB.collection(ctx, Parcel)` and use `c.topology`, `c.name` **and** `database: c.database`; never cache `c` across requests.

`page` counts the same predicate and returns `%Cratis.Arc.Page{items: ..., total: ..., page: ..., size: ...}`. Keep the `{ctx, Parcel}` scope to honor request paging/sort. Explicit `:page` and `:page_size` override request values; pages start at zero and nonpositive size is unbounded. Validate request sizes and sort fields first: a recognized client sort field takes precedence over `:sort`.

For command enrichment, `def provide(%__MODULE__{id: id}, ctx), do: DB.provide(ctx, Parcel, id, :parcel)` supplies `ctx.provided.parcel` (nil on a miss); omit the name for the type-derived key.

## Change application-owned documents only

```elixir
DB.insert(scope, parcel)
DB.insert_many(scope, parcels)
DB.save(scope, parcel)                 # replace by ID, inserting if absent
DB.update(scope, tracking_id, %{"$set" => %{depot_code: next_depot}})
DB.update_many(scope, filter, %{"$set" => %{depot_code: next_depot}})
DB.delete(scope, tracking_id)
DB.delete_many(scope, filter)           # omitting filter deletes every document
schema_collection = DB.collection(ctx, Parcel, purpose: :schema)
DB.create_index(schema_collection, [depot_code: :asc], name: "depot_lookup", sparse: true)
```

Insert/save return `{:ok, document}` (a list for bulk insert); update/delete return `{:ok, count}`, possibly zero. Handle `{:error, reason}`. `unique: true` enforces uniqueness; an insert or save that breaks it returns `{:error, :duplicate}`, not an update. Do not repair projections with these calls.

## Observe changes

```elixir
observe :recent, many: true, watch: [DB.watch(Parcel)] do
  {:ok, DB.all({ctx, Parcel}, sort: [shipped_on: :desc], limit: 20)}
end
```

A watch invalidates the collection, not just matching IDs; rerun the scoped selection (use `find_by_id` for one document). To send a browser only what changed, observe with `stream_observable/6` in a LiveView. List every contributing collection in `watch:` for joins. Change streams require a replica set or sharded cluster. Observers share a stream per database; it resumes after interruption, invalidates observers and closes when the last observer leaves.

## Override placement only when necessary

For simple overrides, `database_resolver: Dispatch.Databases` implements `Cratis.Arc.MongoDB.DatabaseNameResolver.resolve(tenant, options)` and returns the database name. `options` is the `Cratis.Arc.MongoDB.Options` struct, not a keyword list: read `options.database`, and return it unchanged when `Cratis.Arc.Tenancy.default?(tenant)` is true (`nil`, `""`, or `"Default"` or `"[notset]"` in any letter case); `server_resolver: Dispatch.Servers` implements `Cratis.Arc.MongoDB.ServerResolver.resolve(options)`. For tenant-specific servers or rotating identities, add this option inside `mongodb:`:

```elixir
connection_resolution: [
  connection: {:template, database: "dispatch-{tenant}"},
  identity: {:http, endpoint: System.fetch_env!("DIRECTORY_URL"),
                    headers: [{"x-api-key", System.fetch_env!("DIRECTORY_KEY")}]},
  cache_duration: 120
]
```

Both slots default to `:default`; connection applies first, then identity. A resolved database replaces tenant suffixing. Templates accept `:database` and `:connection_string` with `{tenant}` (`Default` for the default tenant), `{storage}` and `{purpose}`; missing substitutions fail. HTTP POST sends storage `MongoDB`, purpose `Runtime` or `Schema`, and `scope.tenant`; `timeout:` defaults to 10000 ms. Return 200 with the chosen `connectionString`, `database`, `identity` or `expiresAt` fields, or 204 to leave this slot unchanged. Keep endpoint credentials separate from database credentials. For rules a template cannot express, set `connection: Dispatch.Connections` to a module implementing `Cratis.Arc.MongoDB.ConnectionResolver.resolve/1`. It receives `%{storage: "MongoDB", purpose: :runtime | :schema, scope: %{"tenant" => t}}` (`t` is `"Default"` for every default tenant: unset, empty, `Default` or `[NotSet]` in any case) and returns `{:ok, %Cratis.Arc.MongoDB.ResolvedConnection{...}}`, `:unchanged` (this slot changes nothing; the identity slot still runs) or `{:error, reason}`. A resolved database applies to the default tenant too, and a database from the identity slot wins over one from the connection slot. Only when neither slot returns a database does the database-name resolver choose it. So the `:unchanged` clause below keeps the bare `database:` name for the default tenant only if the identity slot returns no database for it and the database-name resolver returns the base name:

```elixir
def resolve(%{scope: %{"tenant" => "Default"}}), do: :unchanged
def resolve(%{scope: %{"tenant" => t}}), do: {:ok, %Cratis.Arc.MongoDB.ResolvedConnection{database: "dispatch-" <> t}}
```

Cache duration defaults to 300 seconds; answers are cached per purpose and tenant. Nothing refreshes in the background. Without a returned expiry, the next lookup resolves again once the cache duration passes. With `expiresAt`, the expiry replaces the cache duration: the next lookup from one minute before the earliest returned expiry resolves again. A MongoDB authorization or authentication error (code 13 or 18) from an Arc write or index call (`insert`, `insert_many`, `save`, `update`, `update_many`, `delete`, `delete_many`, `create_index`) drops the cached answer. Read failures, for example from `find` or `count`, do not drop it, and neither does an unreachable server. Pass `purpose: :schema` to `collection/3` (for example before creating indexes) so a configured resolver can return a more privileged identity; the flag itself grants no permissions and runs no migration.

## Test against a real server

There is no in-memory MongoDB. Run the specs against a server you start (a single-node replica set when they observe changes) and give each run its own databases:

```elixir
setup do
  database = Cratis.Arc.MongoDB.Test.unique_database("dispatch")
  Application.put_env(:dispatch, Dispatch.Arc, mongodb: [server: url, database: database])
  Cratis.Arc.Application.refresh(Dispatch.Arc)
  start_supervised!({Cratis.Arc.MongoDB, application: Dispatch.Arc})
  on_exit(fn ->
    {:ok, pid} = Cratis.Arc.MongoDB.Supervisor.start_link(Dispatch.Arc)
    Cratis.Arc.MongoDB.Test.drop_databases(Dispatch.Arc, database, ["north"])
    Supervisor.stop(pid)
  end)
end
```

`put_env` replaces the whole Arc entry of the test environment, so merge in any other keys the specs need; `refresh/1` makes Arc read the changed configuration. `drop_databases/3` drops the default database and those of the listed tenants, and does nothing unless the MongoDB processes run; ExUnit stops supervised children before `on_exit`, so start them again there. `Cratis.Arc.MongoDB.Test.available?(url)` tells whether a server answers, for skipping these specs when none runs; `Cratis.Arc.MongoDB.Test.connect(url)` returns a ready driver connection for checking what was stored.

## Not supported in this SDK

- Relational mappings, provider notifications and graph sessions/views — query through the owning service or implement a separate tenant-scoped adapter.
- Named sink routing, convention packs, derived-type class maps, `TimeOnly`/`TimeSpan`/geo types, legacy Guid representations and injected Mongo clients — the client is a process in the supervision tree and the scope is the context you pass. Match the writer explicitly with a document mapping and managed connection; use a dedicated adapter for incompatible representations.
- Automatic row filtering, Chronicle release/decryption, configurable renderer/watcher quotas and sort allowlists — apply admission before querying, bound pages and subscriptions at the application boundary, and request protected data through its owning service.
- Resilience and command-body logging switches — rely on the watcher's recovery and log destination diagnostics without bodies or credentials. Database OIDC access tokens are refused; resolve supported database credentials instead.
