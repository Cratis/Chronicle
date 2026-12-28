<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/tenant-resolution.md -->
# Tenant resolution

## Contents

- How resolution works
- Choose a strategy
- Tenant registry
- Verify that the tenant exists
- When no tenant resolves
- Let a person choose among several tenants
  - Serve the tenant list
  - Confirmation and removed access
  - In-app tenant switcher
- Anti-patterns

## How resolution works

`Cratis:AuthProxy:TenantResolutions` is an ordered list. The strategies run in order until one resolves a tenant.

```json
{
  "Cratis": {
    "AuthProxy": {
      "TenantResolutions": [
        { "Strategy": "Specified", "Options": { "TenantId": "acme" } }
      ]
    }
  }
}
```

- The proxy removes any `x-cratis-tenant-id` the caller sent and writes the tenant it resolved itself. A caller cannot choose the tenant through a header.
- Arc reads `x-cratis-tenant-id` by default, so an Arc backend behind the proxy needs no tenant selector configuration. See `cratis-arc-isolate-tenant` for what the backend does with the tenant.
- The proxy also writes the same value to `Tenant-ID`. That copy is deprecated; read `x-cratis-tenant-id`.
- A tenant id may contain ASCII letters, ASCII digits and `-`, `.`, `_`, `~`, at most 256 characters. `.` and `..` on their own are not tenant ids. A value outside that rule does not resolve.
- In Cratis products the tenant is what people see as a workspace.

## Choose a strategy

| Situation | Strategy | Options and notes |
|---|---|---|
| One tenant per deployment | `Specified` | `TenantId`. The default for a single-tenant application. |
| A fixed list of customer domains | `Host` | Matches the request host against the tenant registry. |
| A subdomain per tenant, provisioned dynamically | `SubHost` | `ParentHost`. `acme.example.com` resolves to `acme`. No registry lookup, so add verification. |
| The identity provider knows the tenant | `Claim` | `ClaimType`. Matches the claim value against `SourceIdentifiers` in the registry. |
| The tenant is in the path | `Route` | `Pattern`, a regular expression with a named group `sourceIdentifier`, for example `^/tenant/(?<sourceIdentifier>[^/]+)`. Matches against `SourceIdentifiers`. |
| A person belongs to several tenants and picks one | `Selection` | `TenantsEndpoint`. See [below](#let-a-person-choose-among-several-tenants). |
| A fallback when nothing else resolves | `Default` | `TenantId`. Put it last. |

- `Claim` without `ClaimType` reads `http://schemas.microsoft.com/identity/claims/tenantid`, the Microsoft Entra tenant id. Set `ClaimType` for any other provider. The claim is read from the identity the proxy itself authenticated, never from a header the caller sent.
- `SubHost` resolves only a single label directly under `ParentHost`: `foo.bar.example.com` and `example.com` itself do not resolve.
- `SubHost` cannot be combined with `Session:CookieDomain`. The proxy refuses to start, because a session cookie shared across the domain would reach every tenant's host.

## Tenant registry

`Host`, `Claim` and `Route` map what they read to a tenant id through `Cratis:AuthProxy:Tenants`, keyed by tenant id:

```json
{
  "Cratis": {
    "AuthProxy": {
      "Tenants": {
        "acme": {
          "Domains": ["acme.example.com"],
          "SourceIdentifiers": ["acme", "tenant-acme"]
        }
      }
    }
  }
}
```

`Specified`, `Default` and `SubHost` do not use the registry.

## Verify that the tenant exists

`SubHost` accepts any single-label subdomain as a tenant id. Have the proxy ask the application whether the tenant exists before it forwards anything:

```json
{
  "Cratis": {
    "AuthProxy": {
      "TenantVerification": {
        "UrlTemplate": "https://platform.example.com/api/tenants/{tenantId}"
      }
    }
  }
}
```

- Any `2xx` status means the tenant exists and the request proceeds. Any other status or a network error serves the tenant-not-found page.
- `SubHost` can set its own `VerificationUrlTemplate` option, which replaces the global template for that strategy.
- Verification answers "does this tenant exist". It does not answer "may this person enter it". That decision is the application's: its identity details answer (`/.cratis/me`) is resolved per person and tenant, and with the default `Required` verification a refusal keeps the person out.

## When no tenant resolves

The table applies to a request that needs a tenant. The proxy's sign-in pages, invitation and registration paths and a service's `AnonymousPaths` proceed without one, and a deployment that redirects unresolved callers to an invitation lobby sends them there instead.

| Configuration | Signed-in person | Anonymous caller |
|---|---|---|
| `TenantResolutions` has entries, none resolves | The no-organization page with `403` | `401` |
| `TenantResolutions` is empty | The request proceeds without a tenant | The request proceeds without a tenant |

An empty `TenantResolutions` is only possible when no service uses `Required` identity verification. `Required` is the default, and the proxy refuses to start with a `Required` service and no tenant resolution. A single-tenant application satisfies this with `Specified`.

To serve a signed-in person who has no organization yet, such as a lobby under `/lobby`, set `Tenantless: true` on a service. That service needs its own `Hosts` or `PathPrefix` and must not be the `Default` service. It resolves no tenant, forwards no `Tenant-ID`, and is never asked `/.cratis/me`.

## Let a person choose among several tenants

Use `Selection` when one account can belong to several tenants:

```json
{ "Strategy": "Selection", "Options": { "TenantsEndpoint": "https://platform.example.com/api/tenants/selectable" } }
```

`TenantsEndpoint` is an absolute URL the application serves. It answers with the tenants the signed-in person may enter.

| The endpoint answers | Result |
|---|---|
| Exactly one tenant | The tenant is selected automatically. No page is shown. |
| Several tenants | A browser navigation gets the tenant-selection page. Any other caller gets `403`. |
| An empty list, `401` or `403` | The person has no tenant: see [When no tenant resolves](#when-no-tenant-resolves). |
| Unreachable, a timeout, any other status or unparseable JSON | `503`. The person is not reported as having no tenant. |

The selection page links to `/.cratis/select-tenant?tenantId=<id>&returnUrl=<path>`. The proxy asks the endpoint again before it stores the selection: a tenant that is not in the answer gets `400`, and an endpoint that cannot answer gets `503`.

### Serve the tenant list

The proxy calls the endpoint itself, server to server. The browser never calls it.

- **Request.** A `GET` with no body and no tenant. The person arrives in the same identity headers a proxied request carries: `x-ms-client-principal`, `x-ms-client-principal-id` and `x-ms-client-principal-name`. Derive the person from those headers, never from a query parameter or a body.
- **Response.** `200` with a JSON array of `{ "id": "...", "name": "..." }`. An entry with a blank `name`, or an `id` outside the tenant-identifier rule above, is dropped. An empty body counts as an empty list.
- **Answer only what is known.** An empty list, `401` and `403` are all the authoritative answer "this person has no tenant". Return them only when the membership lookup succeeded and found none.
- **Fail with `5xx`.** When the membership store cannot be read, answer `5xx`. Never answer `[]` or `200` from an error handler: the proxy would treat the person as having no tenant and, at the next confirmation, drop the tenant they had selected.

**The call is not covered by a service's signing.** A `ForwardedIdentity` block on a service signs the requests forwarded to that service and nothing else. Until the tenant-list call is signed on its own, any caller that can reach the endpoint can write the identity headers and list another person's tenants. Do both of the following:

1. Sign the call. Put a `ForwardedIdentity` block in the `Selection` options and verify it in the endpoint:

   ```json
   {
     "Strategy": "Selection",
     "Options": {
       "TenantsEndpoint": "https://platform.example.com/api/tenants/selectable",
       "ForwardedIdentity": { "Audience": "tenant-directory", "KeyId": "tenants-2026-01" }
     }
   }
   ```

   Supply `SecretBase64` (32 random bytes, base64) from a secret store: `Cratis__AuthProxy__TenantResolutions__<index>__Options__ForwardedIdentity__SecretBase64`, where `<index>` is the position of the `Selection` entry.
2. Make the endpoint reachable from the proxy only, like the rest of the backend. See [operations.md](operations.md).

- Give the tenant list its own `Audience`, `KeyId` and secret. The one exception: an endpoint under the `Backend:BaseUrl` of a signed service may repeat that service's `Audience`, `KeyId` and secret exactly.
- A signed tenant-list call needs an `https://` endpoint and the proxy's client certificate, as every signed hop does. See [operations.md](operations.md).
- A call the proxy cannot sign is not sent unsigned. It counts as an endpoint that cannot answer.
- At startup the proxy logs each flow as signed or not signed. Check that the tenant-list row says signed; a signed service does not imply it.
- Under Aspire, the `WithSelectionTenantResolution` overload that takes a resource signs the call when that backend is paired. See [aspire.md](aspire.md).

For verifying the signature in an Arc backend see `cratis-arc-host-application` (identity reference).

### Confirmation and removed access

The selected tenant is stored in `.cratis-tenant`, a protected cookie tied to the account that selected it. The proxy does not trust it for the whole session. It confirms the selection against `TenantsEndpoint` when `Session:TenantRevalidationInterval` (default 10 minutes) has lapsed, and remembers a successful confirmation in memory for that long.

| At confirmation the endpoint | Result |
|---|---|
| Lists the selected tenant | The request proceeds. The next confirmation is one interval away. |
| Answers without the selected tenant (another list, an empty list, `401` or `403`) | The proxy deletes `.cratis-tenant` and `.cratis-tenants` and redirects to the same URL, so the person selects again or gets the no-tenant response. |
| Cannot answer | `503`. Both cookies are kept and the tenant is not forwarded until the endpoint confirms it. Anonymous, invitation and registration paths proceed without a tenant. |

- Removed access takes effect within one interval, not on the next request. Lower `TenantRevalidationInterval` to shorten the delay; each confirmation is one call to the endpoint per person and replica.
- An outage of the endpoint therefore stops tenant-scoped requests within one interval. Keep the endpoint as available as sign-in itself.
- Zero or a negative interval turns the periodic confirmation off: a selection is trusted until the person changes it. Use it only when access to a tenant is never removed during a session.
- When a `Host`, `SubHost` or `Route` strategy addresses the tenant and `Selection` is also configured, the addressed tenant is confirmed the same way. A person who is not in it gets `403`.

### In-app tenant switcher

For a person with more than one tenant the proxy keeps a `.cratis-tenants` cookie: a URL-encoded JSON array of `{ id, name }` that script on the page can read.

1. Show the switcher only when the cookie lists more than one tenant. A person with one tenant never gets the cookie.
2. Switch by navigating the browser to `/.cratis/select-tenant?tenantId=<id>&returnUrl=<current path>`.

- The cookie is a display list, not a grant. Every switch is checked against `TenantsEndpoint`, so a stale entry cannot give access to a tenant the person has left.
- The proxy deletes the cookie when a confirmation finds the selected tenant gone. Do not cache its content in the frontend.

## Anti-patterns

- Sending `x-cratis-tenant-id` from the frontend to switch tenant. The proxy removes it. Navigate to `/.cratis/select-tenant`.
- `SubHost` without tenant verification. Any subdomain then becomes a tenant id.
- Treating tenant verification as a membership check.
- Answering the tenant list with `[]` when the membership store is down. Answer `5xx`.
- Relying on a service's `ForwardedIdentity` block to protect `TenantsEndpoint`. Sign the tenant-list call in the `Selection` options.
- Putting `Default` or `Specified` before another strategy. They always resolve, so nothing after them runs.
- Configuring tenant selection in the backend as well. Keep Arc's default header selector and choose the strategy in the proxy only.
