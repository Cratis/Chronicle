<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/elixir-access.md -->
# Configure request access on the Elixir host

Put these settings under `config :depot, Depot.Arc` in the owning OTP app. Configure only the mechanisms the deployment needs.

## Principal and delegation

By default `Cratis.Arc.Authentication.FromAssigns` reads a verified `:arc_principal`, `:current_scope` user or `:current_user` from upstream Plug assigns. To handle another credential, configure `authentication: [Depot.SessionAuth, Cratis.Arc.Authentication.FromAssigns]`. Each handler implements `Cratis.Arc.Authentication.authenticate/1`: `{:authenticated, principal}` succeeds, `:anonymous` continues, `:failed` stops with 401. Never construct a principal from an unverified token.

For an authenticating ingress only, register the Microsoft handler. Block direct backend access, use TLS and strip and replace client-supplied identity headers at ingress. The unsigned option alone trusts those headers; prefer signed forwarding when the ingress supports it:

```elixir
config :depot, Depot.Arc,
  authentication: [Cratis.Arc.Authentication.MicrosoftIdentityPlatform],
  trust_forwarded_identity_headers: true,
  forwarded_identity: [enabled: true, audience: "dispatch",
    keys: [[key_id: "ingress", secret_base64: System.fetch_env!("DISPATCH_FORWARD_KEY")]]]
```

Trust, signing and delegation default off. Supply one to eight distinct IDs and standard-base64 secrets of exactly 32 random bytes each. Signed mode has no unsigned fallback. A signature is accepted from 60 seconds in the past to 30 seconds ahead, so keep every node's clock synchronized with the ingress. Each nonce is accepted once per audience and key. Replay memory (up to 100,000 entries; a full cache rejects new requests) lives in the supervised Arc process on each node, so a replay is refused only on the node that saw the original; give each node its own key, or route a caller to one node, when that matters. Without the supervised Arc instance every signed request is rejected. To rotate, add the new key, switch the ingress to it, then remove the old key once its last signatures have expired. The signature does not attest tenant membership or body integrity.

If the ingress delegates, add `on_behalf_of: [enabled: true, issuer: "https://ingress.example", audience: "dispatch", service: "dispatch", signing_keys: [[key_id: "support", public_key_pem: System.fetch_env!("SUPPORT_PUBLIC_PEM")]]]` alongside handler and trust settings. Arc validates the RS256 assertion with RSA public keys (at least 2048 bits); optional `service` binds it to this service, `clock_skew` defaults to 30 seconds. Authorize the represented principal; preserve `principal.actor` for attribution. The actor's roles never grant the represented user access; to restrict by who is acting, check the actor explicitly (see `cratis-arc-authorize-request`).

### Cookie sessions

Arc verifies no CSRF token, and because the Arc plug runs before the router, Phoenix's `:protect_from_forgery` does not cover Arc routes. When browsers authenticate with a session cookie, put a plug before the Arc plug that rejects state-changing requests lacking a header a cross-site form cannot set:

```elixir
def call(%{method: m} = conn, _opts) when m in ["POST", "PUT", "PATCH", "DELETE"] do
  case Plug.Conn.get_req_header(conn, "x-requested-with") do
    ["dispatch"] -> conn
    _ -> conn |> Plug.Conn.send_resp(403, "Missing client header") |> Plug.Conn.halt()
  end
end

def call(conn, _opts), do: conn
```

Have the web client send that header on every request. Bearer tokens in `Authorization` need no such guard, and LiveView calls are covered by Phoenix's socket origin and token checks.

## Identity, policies and tenant

- **Application entry:** `identity_details: Depot.IdentityDetails` selects the provider for `/.cratis/me`; without one Arc passes the route through. Otherwise it discovers a single `Cratis.Arc.Identity.Provider`. In that module `use Cratis.Arc.Identity.Provider, details: Depot.Profile` and implement `details(context)` returning `{:ok, details}` for admission or `{:unauthorized, details}` for 403. `context` is a `Cratis.Arc.Identity.Context` with `id` (`"unknown"` when absent), `name`, `claims` (`{type, value}` string pairs, one `{"role", role}` per role), `principal` and `tenant`; `Cratis.Arc.Identity.Context.context(context)` gives the operation context for tenant-scoped reads. It runs on every identity request, so cache expensive lookups. Unauthenticated callers get 401 without the provider running. This is not operation authorization.
- **Development rosters:** in development-only candidate modules declare `@behaviour Cratis.Arc.Identity.UsersProvider` with `def users, do: [%Cratis.Arc.Identity.User{user_id: "dispatcher", user_details: "Dispatch"}]`; analogously implement `Cratis.Arc.Identity.TenantsProvider` with `def tenants, do: [%Cratis.Arc.Identity.Tenant{id: "north", name: "North"}]`. Neither list grants access.
- **Shared rules:** `policies: [release: Depot.ReleasePolicy], filters: [Depot.MembershipFilter]` installs named `Cratis.Arc.Policy` modules and cross-cutting `Cratis.Arc.Filter` modules; both lists start empty. See `cratis-arc-authorize-request`.
- **Selection:** `tenancy: [resolver: :claim, claim_type: "dispatch_tenant"]` selects from the authenticated principal (claim default `tenant_id`). Default `:header` uses `tenant_header` (`x-cratis-tenant-id`) unless overridden by `tenancy[:header]`. Alternatives: `:query` with `query_parameter` (default `tenantId`); `:subdomain` with required owned `base_domain` (one label, otherwise header fallback); `:fixed` or `:development` with `tenant_id` (default `development`); or a `Cratis.Arc.Tenancy` module implementing `resolve(conn, principal, options)`. Strip untrusted fallback headers. Enforce membership separately before tenant data access. A named tenant scopes Chronicle calls unless `:namespace` was explicitly set.

## Availability

```elixir
defmodule Depot.Availability do
  use Cratis.Arc.Availability.Definition
  audience "Dispatchers", "Dispatch workstations"
end

config :depot, Depot.Arc,
  availability: [definition: Depot.Availability, audience_source: Depot.Audiences,
    suspension_source: Depot.Suspensions]
```

Declare `available for: "Dispatchers"` in the gated command. Implement `Cratis.Arc.Availability.AudienceSource.grants/1` over the subject's tenant/user/application, returning `{:ok, names}`; `Cratis.Arc.Availability.SuspensionSource.suspended/0` returns `{:ok, paths}`. Suspension takes precedence. Missing access denies (403); return `{:error, reason}` for an undecidable lookup (retryable 503). Call `Cratis.Arc.Availability.changed(Depot.Arc)` after changes; configure `pubsub: Depot.PubSub` inside `availability` for cross-node notifications with Phoenix PubSub. Availability enables the `/.cratis/availability` observable. To ask whether one part is offered for given input before showing it, call `Cratis.Arc.Availability.unavailable(ctx, part: inspect(Depot.Dispatch.AssignTruck), arguments: %{truck: truck_id})`; it returns `{:ok, refused}`, where an empty list means available, and the server still gates execution. `Cratis.Arc.Availability.Manifest.to_json(Depot.Arc)` returns the availability manifest as JSON to write to a file for review and contract tests; `decode/1` reads one and `decide(document, name, %{audiences: [...], values: %{...}})` decides a part from it. `GET /.cratis/availability/model` is served whenever availability is configured, under `:introspection`. Availability overrides travel per request in `x-cratis-availability-overrides`: accepted as sent only on a development host (`:development_host`, default `false`; Mix `:dev` does not enable it and `:auto` raises `ArgumentError`; set `true` in `config/dev.exs` only on an isolated local host), elsewhere only inside a rehearsal that declares `overrides:`.

## Not supported in this SDK

No native verified session/workload/PAT registry, named-scheme selector, ingress certificate trust setting or capability-group gate. Verify transport at ingress and credentials in authentication middleware, then authorize operations. No independent identity catalog hiding, role-based introspection setting or identity-cookie secure-policy switch: restrict discovery paths at ingress or disable introspection, and set secure transport on cookies owned by the session layer.
