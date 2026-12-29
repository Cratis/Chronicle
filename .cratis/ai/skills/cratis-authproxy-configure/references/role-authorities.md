<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/role-authorities.md -->
# Role authorities

A role authority is an endpoint AuthProxy asks which roles a caller has for one service, for example the access-control endpoint Cratis Identity serves for a product: `/.cratis/access/{product}/me`. Use it when roles are assigned outside the identity provider and the backend's `[Roles]` must see them.

Without `RoleAuthorities` nothing changes: the forwarded roles are the session's own.

## Contents

- Configure
- What each answer does
- When authorities are asked
- Trusting a service's own roles
- Before you add one
- Aspire
- Cratis Identity access control

## Configure

Set `RoleAuthorities` on a service under `Cratis:AuthProxy:Services:<name>`:

```json
"RoleAuthorities": [
  {
    "Name": "identity",
    "Url": "https://identity.example.com/.cratis/access/7c4d2a1e-3f60-4b8e-9b51-2f0c8d6a9e13/me",
    "IdentityVerification": "BestEffort",
    "Timeout": "00:00:05"
  }
]
```

| Property | Meaning |
| --- | --- |
| `Name` | 1-64 letters, digits, periods, underscores or hyphens; unique per service ignoring case. |
| `Url` | Absolute, asked with `GET`. HTTPS only, except a loopback address or the `LocalDevelopment` profile. No credentials or fragment. |
| `IdentityVerification` | `BestEffort` (default) or `Required`. |
| `Timeout` | Default `00:00:10`. Zero or negative waits without bound. |
| `ForwardedIdentity` | The authority's own signing settings. It never borrows a service's or tenant selection's signing material or v2 key ID, and two authorities share them only with the same audience, key ID and normalized destination; otherwise startup stops. Unset sends the call unsigned. |

The roles returned are added to the session's roles (provider roles plus `anonymous` and `authenticated`) and forwarded in `x-ms-client-principal` to that service only. Arc turns each into a role claim. An authority answers the `/.cratis/me` envelope; AuthProxy reads `roles`. Only non-blank strings of at most 128 characters without control characters or edge whitespace count, at most 100 per answer and 200 per service.

## What each answer does

| Mode | Admits | Roles come from |
| --- | --- | --- |
| `BestEffort` | Always; it never refuses a caller. | An answer with a positive verdict or no verdict. A `403`, negative verdict, failure or unreadable answer adds none. |
| `Required` | Only an explicit `isAuthorized: true`. A `403` or `false` refuses with `403`; an unreachable or failing authority refuses with `503`. | The positive answer. |

On a bearer route a `Required` refusal answers `403` with `{"error":"forbidden"}`, or `503` with `{"error":"service_unavailable"}`.

## When authorities are asked

- Browser sessions: whenever AuthProxy resolves identity, it asks every service's `/.cratis/me` first, then each service's authorities in listed order. A request with no resolved tenant carries no authority roles.
- Bearer routes: the service's authorities are asked, never its own `/.cratis/me`, about the token's subject and tenant. AuthProxy sends `x-cratis-client-id` (the token's `azp`, else `client_id`), so an authority can grant roles to a machine client. A token's own role claims are still dropped; only authorities add roles.

## Trusting a service's own roles

A service's own `/.cratis/me` never grants a role by default. `TrustServiceRoles: true` on the service forwards the `roles` it answers back to that same service, alongside its authorities' roles, and never to another service. A bearer token still never grants a role by itself.

## Before you add one

- Granted roles are remembered on the server for `Session:IdentityRevalidationInterval` (ten minutes by default). A role withdrawn at the authority can still be forwarded for up to that long; zero asks on every request. Roles from an on-behalf session are not remembered.
- Roles are remembered per AuthProxy instance. A request reaching another replica resolves the caller again, so expect extra identity traffic after a deployment.
- The readable `.cratis-identity` cookie never carries authority roles. The sealed `.cratis-identity-authorization` record is version 3 and carries a digest of them; adding an authority or switching its mode makes existing records resolve again.

## Aspire

`WithRoleAuthority(serviceName, name, url, mode, timeout)` takes an absolute URL. `WithRoleAuthority(serviceName, name, authorityResource, path, mode, endpointName, timeout)` takes a resource and a path; in run mode it selects the `LocalDevelopment` profile so plain HTTP works, while a published deployment needs HTTPS. Mode defaults to `IdentityVerificationMode.BestEffort`. Authorities are asked in the order added.

```csharp
authproxy
    .WithBackend("main", api)
    .WithRoleAuthority("main", "identity", identity, "/.cratis/access/7c4d2a1e-3f60-4b8e-9b51-2f0c8d6a9e13/me");
```

The Aspire documentation shows no method for `TrustServiceRoles`; set it as the configuration key `Cratis:AuthProxy:Services:<name>:TrustServiceRoles`.

## Cratis Identity access control

Cratis Identity access control is the authority for the case where an operator assigns roles per tenant (source: the Cratis Identity access control documentation).

- The product declares its roles in Arc (`[assembly: DeclareRole(...)]`, a `Role` type or `arc.Authorization.DeclareRole(...)`; see `cratis-arc-authorize-request`). `Cratis.Identity.AccessControl.Declaration` (`AddAccessControlDeclaration()`, required setting `Product` with the product Guid) reports them with what each command and query requires as `AccessControlDeclared` to the product's outbox. Only declared roles become effective. A role that is assigned but not declared is kept and never effective.
- Cratis Identity has two roles of its own: `cratis-identity:access-administrator` assigns and withdraws roles and manages groups in a tenant; `cratis-identity:access-reader` reads them. A product role can carry them so the tenant's owners administer access without a separate assignment.
- Assignments are per tenant. A member (identity provider plus subject) holds a role directly or through a group; groups belong to Cratis Identity, not the identity provider. There are no roles across tenants.
- Machine callers: a role assigned to the system is held by every machine caller; a role assigned to a named system is held by that client id, in addition. Only the operator decides about machine callers.
- Effective roles are expanded through `carries`, transitively, then limited to the declared roles and Identity's own. A role marked operator only can be assigned only by the operator.
- Point the authority at `GET /.cratis/access/{product}/me` (the `{product}` is the product Guid). It always answers `isAuthorized: true`, so `BestEffort` is the usual mode. An unknown product answers `404`. Decisions are read on every request; the declaration is cached 30 seconds.
- The signature on the call covers the principal, on-behalf headers and tenant but not `x-cratis-client-id`: expose the endpoint to AuthProxy only.
- When Cratis Direct operates the product, roles are reported through Showrunner GuestList (`AddGuestListRoles()`), not `AccessControlDeclared`.
