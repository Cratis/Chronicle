<!-- cratis-ai-managed: skills/cratis-arc-isolate-tenant/references/elixir.md -->
# Resolve and verify tenant scope in Elixir

## Admit a named tenant before dispatch

In a supervised `Cratis.Arc.Application`, authenticate the Plug request before Arc dispatch. With the default `FromAssigns` handler, assign a verified `Cratis.Arc.Principal` with trusted grants to `conn.assigns[:arc_principal]`; never derive memberships from the selection header. Leave `trust_forwarded_identity_headers` disabled unless authenticated ingress replaces the headers and clients cannot reach the backend directly. Names are illustrative.

The default resolver reads `x-cratis-tenant-id`. For an application whose commands and queries all require named tenants, register both filter callbacks:

```elixir
# config/runtime.exs
config :dispatch, Dispatch.Arc, filters: [Dispatch.RequireMembership]
```

```elixir
defmodule Dispatch.RequireMembership do
  @behaviour Cratis.Arc.Filter
  def on_command(ctx, _descriptor), do: admit(ctx)
  def on_query(ctx, _descriptor, _query), do: admit(ctx)

  defp admit(%{principal: principal, tenant: tenant}) do
    grants = List.wrap(principal.claims["dispatch_tenants"])
    if principal.authenticated? and not Cratis.Arc.Tenancy.default?(tenant) and tenant in grants do
      :ok
    else
      {:unauthorized, "Named tenant membership required"}
    end
  end
end
```

`ctx.tenant` is a string or `nil`. `Tenancy.default?/1` treats `nil`, `""`, and case-insensitive `"Default"` and `"[notset]"` as default. Resolution does not reject these. If grants live outside the principal, replace the claim comparison with a positive lookup for the verified principal and selected tenant; fail closed on lookup failure.

## Choose one resolver

Set `tenancy:` in the same application config only when changing selection:

| Application option | Use and behavior |
|---|---|
| `tenancy: [header: "x-dispatch-tenant"]` | Override the header name; `:header` is the default resolver. The nested header takes precedence over top-level `:tenant_header`. Reads the first value, trims it, returns `nil` for blank or missing. |
| `tenancy: [resolver: :query, query_parameter: "depot"]` | Select a trimmed query-string value; omit the name for `tenantId`. |
| `tenancy: [resolver: :claim, claim_type: "active_depot"]` | Select a trimmed string or first list entry from the authenticated principal's claims; omit the type for `tenant_id`. No usable claim means no selection. |
| `tenancy: [resolver: :subdomain, base_domain: "dispatch.example"]` | Select exactly one label before the normalized base domain. Bare, unrelated, deeper hosts and IP literals fall back to the header; strip or validate it at ingress. Set nested `:header` to rename this fallback. Use ASCII/punycode labels for internationalized domains. |
| `tenancy: [resolver: :fixed, tenant_id: "north"]` | Always select this deployment tenant, regardless of caller. Omitting `:tenant_id` gives `"development"`. |
| `tenancy: [resolver: :development]` | Stable local tenant, same behavior and override as `:fixed`. |
| `tenancy: [resolver: Dispatch.SessionTenant]` | Select with an application module implementing `Cratis.Arc.Tenancy`, as below. |

```elixir
defmodule Dispatch.SessionTenant do
  @behaviour Cratis.Arc.Tenancy
  def resolve(conn, _principal, _options), do: conn.assigns[:verified_session_tenant]
end
```

Populate that assign from a verified session before dispatch. `Cratis.Arc.Tenancy.resolve(conn, principal, config)` uses the normalized options returned by `Cratis.Arc.Tenancy.options(config)`. At startup Arc calls `Cratis.Arc.Tenancy.validate!(config)`; subdomain selection needs a valid base of at least two DNS labels, not an address literal. Use a domain you control. This is not general validation of custom options or membership.

## Route storage and background work

With Arc MongoDB configured, use `Cratis.Arc.MongoDB.collection(ctx, Dispatch.Ticket)` inside the operation for reads and writes. Default naming uses the configured database for the default tenant and `<database>+<tenant>` for named tenants. Check the actual target with `Cratis.Arc.MongoDB.database(ctx)`. That MongoDB database is separate from Chronicle's namespace.

A named tenant becomes the `namespace:` of every Chronicle call made through `ctx.chronicle`; the default tenant adds no namespace, so calls use the client's configured namespace. Arc routes a command's appended events this way. Pass `ctx.chronicle` to read-model calls too, such as `Cratis.Chronicle.all(Dispatch.TicketSummary, ctx.chronicle)` or `Cratis.Chronicle.read_model(Dispatch.TicketSummary, id, ctx.chronicle)`, so reads and writes use the same tenant namespace. An explicit `namespace:` in the `chronicle:` options overrides tenant routing.

For a trusted job, authorize a named tenant before constructing its explicit context. For example, with `tenant` already admitted and `opts` the application Chronicle options:

```elixir
ctx = Cratis.Arc.Context.new(application: Dispatch.Arc, tenant: tenant,
  chronicle: Cratis.Arc.Tenancy.chronicle_options(opts, tenant))
```

Pass this context to the job's storage calls; build a new one for the next job. `chronicle_options/2` adds `namespace: tenant` only for named tenants without an explicit namespace. Write the same ticket ID with different destinations in two tenants and read it back as each; verify missing or unauthorized selections reach neither handler nor storage.

## Publish a development chooser

Implement the provider in the application's discovered modules; these entries offer choices, not grants:

```elixir
defmodule Dispatch.Depots do
  @behaviour Cratis.Arc.Identity.TenantsProvider
  def tenants, do: [%Cratis.Arc.Identity.Tenant{id: "north", name: "North depot"}]
end
```

## Not supported in this SDK

- Ordered resolver lists: choose one resolver or implement explicit precedence in `resolve/3`.
- Required-tenant and membership-claim switches, dedicated membership evaluator and strict validator membership: enforce admission in the command **and** query filter, not in suppressible validation.
- Ingress verification declaration and duplicate-header preservation requirement: reject ambiguous selectors before any proxy combines or drops them; still check membership in Arc.
- Ambient tenant scope: pass a fresh explicit context; never rely on process-local state to route another job.
