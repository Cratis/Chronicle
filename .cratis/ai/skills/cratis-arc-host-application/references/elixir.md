<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/elixir.md -->
# Host Arc in an OTP application

Add `:cratis_arc` and a Plug server such as `:bandit` to the Mix dependencies; fetch with `mix deps.get`. In an Igniter project `mix igniter.install cratis_arc` adds Arc and enables the analyzer. In `mix.exs`, have `application/0` return a keyword list including `mod: {Depot.Application, []}`. Names are illustrative.

```elixir
defmodule Depot.Arc do
  use Cratis.Arc.Application, otp_app: :depot
end

defmodule Depot.Signal do
  defstruct state: ""
end

defmodule Depot.Dispatch.Signals do
  use Cratis.Arc.ReadModel, model: Depot.Signal

  query :status, many: false, allow_anonymous: true do
    {:ok, %Depot.Signal{state: "ready"}}
  end
end

defmodule Depot.Router do
  use Plug.Router
  plug Cratis.Arc.Plug, application: Depot.Arc
  plug :match
  plug :dispatch
  match _, do: send_resp(conn, 404, "Not found")
end

defmodule Depot.Application do
  use Application
  def start(_type, _args) do
    children = [Depot.Arc, {Bandit, plug: Depot.Router, port: 4000}]
    Supervisor.start_link(children, strategy: :one_for_one)
  end
end
```

Run `mix run --no-halt`; `curl -fsS http://localhost:4000/api/dispatch/status` should return `isSuccess: true` and `data.state` equal to `ready`. If embedding in Phoenix, put the same Arc plug in the existing endpoint after caller authentication and before the router; do not start a second listener. Arc halts matched requests and passes misses through.

## Composition and discovery

- **Trusted in-process calls:** supervise `Depot.Arc` without a listener. `Cratis.Arc.query(Depot.Arc, Depot.Dispatch.Signals, :status)` returns a query result. For a command use `Cratis.Arc.execute(Depot.Arc, {Depot.Dispatch.Release, wire_map})`; pass `validate_only: true` for validation. `Cratis.Arc.context(Depot.Arc, tenant: tenant)` builds operation context, not proof of membership.
- **Chronicle:** only for event-backed operations, supervise `{Cratis.Chronicle.Client, connection_string: url, event_store: "dispatch", otp_app: :depot}` before Arc. For a named client set `chronicle: [client: Depot.Chronicle]` on Arc; operations use `ctx.chronicle`.
- **Configuration:** `config :depot, Depot.Arc, route_prefix: "service", segments_to_skip: 2` overrides `use` options by top-level key, not recursive merge. Defaults are `"api"` and one leading namespace segment. The remaining namespace and operation name become kebab-case path segments. Keep generated clients aligned: `mix arc.gen.proxies --application Depot.Arc --output assets/src/arc`; add `--check` to detect drift.
- **Discovery:** scans compiled modules in `:otp_app` for `__arc__/0`. `artifacts: [Depot.Dispatch.Signals]` replaces the candidate set, including for provider discovery; duplicate command or duplicate query routes fail startup. `Cratis.Arc.Application.artifacts(Depot.Arc)` lists command and read-model descriptors.
- **Display:** `display_names: :as_declared` preserves declared IDs in structure and event model; alternatives are `:pascal_case` (default), `:kebab_case` or a unary formatter. Not a route change.
- **Storage:** for documents add `:cratis_arc_mongodb`, configure `mongodb: [server: url, database: "dispatch"]` and insert `{Cratis.Arc.MongoDB, application: Depot.Arc}` after Arc and before HTTP. See `cratis-arc-connect-storage` for tenant routing. Chronicle is independent.

## HTTP and operations

- **Methods:** commands use POST, with `/validate` for validation. Queries accept GET and QUERY; `query ..., http_method: :query` changes generated client preference, not accepted methods.
- **Frontend:** after Arc but before the router add `plug Cratis.Arc.Plug.SinglePage, root: "priv/static/app"`. GET/HEAD serves an existing file by MIME type, otherwise HTML navigation falls back to `index.html`. Set `index: "app.html"` for another entry. If changing the route prefix, supply `api_prefixes: ["/service/", "/.cratis/"]` so API misses pass through rather than returning HTML (defaults: `/api/`, `/.cratis/`). Use native static middleware for a different mount or content policy.
- **Request budget:** `max_body_bytes: 262_144` caps Arc's JSON body read (default 1,000,000 bytes); configure any preceding `Plug.Parsers` separately. `correlation_header: "x-request-id"` replaces `x-correlation-id`. Keep `expose_exceptions` false (default); `true` exposes messages and traces for isolated debugging.
- **Discovery access:** `introspection: false` removes the commands, queries, structure, identity-details schema, users and tenants catalogs without disabling `/.cratis/me`. Default `:authenticated`; `:anonymous` is an explicit public catalog.
- **Event model:** `event_model: true, event_model_apps: [:dispatch_rules]` serves the explorer with another app's embedded models. Default `false`; opt in with `event_model: true` in `config/dev.exs`. `:auto` is rejected. Disabling introspection also disables the viewer.
- **Live queries:** use a WebSockAdapter-compatible listener for direct upgrades or `/.cratis/queries/ws`; preserve upgrades at ingress. GET an observable for a snapshot, or request `Accept: text/event-stream` for SSE. Multiplex SSE via `/.cratis/queries/sse` and its POST `subscribe` and `unsubscribe` subpaths; disable proxy buffering for streams.

For the request-side host settings read [Access and availability](elixir-access.md).

## Not supported in this SDK

- No Arc-owned listener, port groups, controller switch, host name-in-route switches, global QUERY toggle or OpenAPI dialect selector. Compose native listeners/routers, use generated routes and enforce allowed verbs at ingress.
- No Arc header/query/response limits, worker/queue or shutdown budgets, configurable observable origin/lifetime/frame/queue budgets or query-health dashboard. Bound traffic and upgrades at the listener/ingress; instrument your supervisor and handlers. An external limit is not an internal subscription quota.
- No host transaction/compensation scope registry, severity ceiling, read-protection rollout, calendar or serializer metadata registry. Manage resource cleanup and protected decisions in application code; represent explicit zones and wire types in the operation contract.
- No built-in relational/graph adapter, graph views or MCP host. Use a separately owned integration, not a fictitious Arc option. Access-specific gaps are in the access reference.
