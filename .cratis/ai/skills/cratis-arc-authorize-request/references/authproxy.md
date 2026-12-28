<!-- cratis-ai-managed: skills/cratis-arc-authorize-request/references/authproxy.md -->
# Behind Cratis AuthProxy: who authenticates what

## Contents

- The boundary
- Choose how a path is admitted
- Bearer routes
- Anonymous paths
- Sign-in providers
- Sessions across tenant hosts
- On-behalf sessions
- Verify

Read this when the application is deployed behind Cratis AuthProxy. It is deployment configuration under `Cratis:AuthProxy:Services:<service>` and applies to every backend language. Names below are illustrative.

This reference covers what the application may rely on and which paths a service opens. To set up AuthProxy itself (sign-in providers, the claim gate that admits people, tenant resolution, sessions and sign-out, routing and operations), use the `cratis-authproxy-configure` skill.

## The boundary

- AuthProxy decides who the caller is before the request reaches the application. The application trusts the principal and tenant AuthProxy forwards and authorizes that identity; it does not check passwords, session cookies or issuer tokens itself. The one exception is a personal access token, which AuthProxy passes on unverified (see Bearer routes).
- The boundary holds only when nothing reaches the application around AuthProxy. Restrict the application's listener to the proxy at the network level. AuthProxy removes caller-supplied identity and tenant headers and writes its own; a route that bypasses it does neither.
- Forwarded identity is not authorization. The application still declares sign-in, roles and policies on each operation and must still check tenant membership on tenant-scoped operations.
- Identity verification is `Required` by default for a service with a `Backend`: after sign-in AuthProxy asks the application's `/.cratis/me` and admits a browser caller only on an explicit positive verdict. A refusal, an error, a timeout or an answer without a verdict denies. The application must therefore answer that endpoint with whether this person may use it.
- To take a service out of verification, set `ResolveIdentityDetails: false` on it, for example a static-file server that cannot answer `/.cratis/me`: AuthProxy then skips only that service's `/.cratis/me`; every other participating service is still asked and can still deny. The supported `IdentityVerification` modes are `Required` (default) and `BestEffort`. A `BestEffort` service causes a denial only when it answers 403, or when AuthProxy is configured to sign the call to it and cannot sign it. A 200 that says "not authorized", an error, a timeout or an unreachable service causes no denial from that service, but another service or a later gate can still deny the request. Use it only for a service that merely adds display details, never for the service that decides who may enter.

## Choose how a path is admitted

| Caller | Declare on the service | What the application receives |
| --- | --- | --- |
| A person in a browser | Nothing; this is the default | The signed-in principal and tenant. |
| A program with an access token from an authorization server (CLI, MCP client, another service) | A `BearerRoutes` entry with `Issuers` | The principal built from the validated token, without the token's role claims, and the tenant from the token's tenant claim. |
| A program you run (importer, scanner, job), with a client id and secret the application stores | `ClientCredentials` on the service; the program gets a token at `POST /.cratis/token`. Set it up with `cratis-authproxy-configure`. | A principal the proxy authenticated, and the tenant the application named for that client. |
| A program with a personal access token | A `BearerRoutes` entry with `PersonalAccessTokens` | The unverified token in `Authorization`; no principal and no tenant. |
| Anyone, without an account (health, public content, public metadata, a signed link, a signed webhook) | An `AnonymousPaths` entry | No identity at all. |

For a caller you run yourself (your own importer, scanner or webhook sender), default to client credentials: the proxy authenticates it and the application receives a caller it can trust. Use an `AnonymousPaths` entry only when a third party signs requests its own way and cannot fetch a token. Avoid an anonymous path guarded by an API key the application checks itself.

```json
{
  "Cratis": {
    "AuthProxy": {
      "Services": {
        "dispatch": {
          "Backend": { "BaseUrl": "http://dispatch:8080/" },
          "AnonymousPaths": [ "/api/webhooks/carrier" ],
          "BearerRoutes": [
            {
              "PathPrefix": "/mcp",
              "Issuers": [ { "Issuer": "https://identity.example.test/" } ],
              "Audiences": [ "dispatch-api" ],
              "RequiredScopes": [ "dispatch:read" ],
              "AcceptWithoutIdentityVerification": true
            }
          ]
        }
      }
    }
  }
}
```

The `dispatch` service has a backend, so it takes part in identity verification and the bearer route must set `AcceptWithoutIdentityVerification: true`; without it AuthProxy refuses to start. Setting it is a promise that the application checks tenant membership itself on every request under `/mcp`.

## Bearer routes

A bearer route admits two kinds of credential and treats them differently. It does not validate API keys or any other secret.

### Issuer tokens

- `PathPrefix` is a full external path, matched case-insensitively on segment boundaries; the longest matching prefix wins.
- `Issuers` names the accepted authorization servers. A token is accepted when its `aud` names at least one of `Audiences`; set `RequireSingleAudience: true` to refuse a JWT that names more than one. `RequiredScopes` must all be present.
- The tenant is read from the token claim named by `TenantClaimType` (default `tid`). A token without exactly one tenant is refused with 403; there is no fallback tenant. With `Host`, `SubHost` or `Route` tenant resolution, a token naming another tenant than the addressed one is refused with 403.
- Set `Introspection` on an issuer when a revoked token must stop working quickly; without it a token is accepted until it expires.
- The forwarded principal carries the token's claims except role claims, which are always dropped: roles come from the application, never from the token. Only a configured role authority (for example Cratis Identity access control) adds roles to a bearer caller, and it is asked with `x-cratis-client-id`; see `cratis-authproxy-configure` (`references/role-authorities.md`). Authorize a token caller by scope, policy or the application's own membership data.
- The `Authorization` header is not forwarded to the backend unless the route sets `ForwardAuthorizationHeader`. The backend authorizes the forwarded principal.

### Personal access tokens

- `PersonalAccessTokens: { "ResourceKey": "<key>" }` makes the route accept tokens that start with `<key>_pat_`. AuthProxy checks only the token's shape, checksum and resource key. It does not authenticate the token, and none of the issuer, audience, scope and tenant checks above run.
- The request is forwarded with the `Authorization` header intact, whatever `ForwardAuthorizationHeader` says, and with no principal and no tenant header.
- The application is the only check. It must authenticate the token and then authorize the tenant and the resource on every request, and refuse a request under this route that carries no valid token.
- A route may declare both `Issuers` and `PersonalAccessTokens`. Each credential is handled as one kind and never retried as the other.

### Both kinds

- A bearer route never asks `/.cratis/me`. While any service requires identity verification (the default), AuthProxy refuses to start unless every bearer route sets `AcceptWithoutIdentityVerification: true`. The setting does not relax anything for browser callers.
- A bearer route that overlaps an anonymous path, or that names no credential source (issuer tokens need at least one issuer and one audience), stops AuthProxy at startup.

## Anonymous paths

- An entry is a path prefix and opens everything below it, including routes added later. Name the narrowest path, and keep the reason beside the entry.
- AuthProxy forwards no identity on an anonymous path: principal, tenant and `Authorization` headers are removed, also for a signed-in caller. An operation that needs the caller must not sit under an anonymous path.
- Never list a path that accepts a bearer token, API key or other caller credential (such as `/mcp` or an API prefix). For issuer tokens or personal access tokens declare a bearer route. AuthProxy has no API-key check: an endpoint keyed that way authenticates the key itself, behind `PassCallerAuthorizationPaths` when the key travels in `Authorization`.
- `PassCallerAuthorizationPaths` forwards the caller's `Authorization` header unchanged on a path that is also listed in `AnonymousPaths`; an entry missing from `AnonymousPaths` stops AuthProxy at startup. AuthProxy does not validate that header, so the application becomes the only check. Reserve it for a request that proves itself with its own scheme; prefer a bearer route for tokens.
- An entry that is not a rooted path of literal segments is discarded with a startup warning, and the path stays authenticated.

## Sign-in providers

Declare the identity providers in one place only. For a Screenplay deployment, list them as `Kind` and `Identity` pairs under `Cratis:AuthProxy:Application:Providers` and supply their values per environment (`cratis-environments-and-secrets` skill). Only a standalone AuthProxy without that list configures them directly under `Cratis:AuthProxy:Authentication` (`OidcProviders`, `OAuthProviders`). With both present AuthProxy exits with code 78 before it listens, reporting that `Cratis:AuthProxy:Application:Providers` cannot be combined with providers configured under `Cratis:AuthProxy:Authentication`. Remove one of the two; do not split the providers between them.

## Sessions across tenant hosts

`Session:CookieDomain` shares one sign-in across hosts under a parent domain. With `SubHost` tenant resolution AuthProxy refuses to start, and no setting overrides that: the host-only session cookie is what keeps one tenant's session off the next tenant's host, and AuthProxy's tenant verification only confirms that the tenant exists, not that the person belongs to it. Choose one:

- Keep `SubHost` and leave `CookieDomain` empty, so each tenant host signs in separately.
- Resolve tenants another way, such as the `Claim` strategy, and then set the cookie domain.

With a cookie domain:

- Use the narrowest domain that covers every service host. AuthProxy refuses to start when a host listed in a service's `Hosts` is outside it, or when the domain is an IP address, a top-level domain, a wildcard or has a port.
- `SameSite=Lax` does not separate sibling subdomains, so treat every host under the domain as one trust boundary.

Cookie scope only decides what a browser sends. AuthProxy does not bind a session to a host, so a session cookie copied to another host of the same AuthProxy still authenticates there, with or without a cookie domain. Authenticating does not grant that host's tenant; separate gates decide that:

- **Credential binding:** a session bound to another tenant, through a bound tenant-selection cookie or a `Claim` tenant, is refused with 403 before any membership lookup, even for a member of both tenants.
- **Membership confirmation:** when `Selection` is configured, AuthProxy confirms through the tenants endpoint that the person belongs to a tenant addressed by `Host`, `SubHost` or `Route`, and trusts that confirmation until `Session:TenantRevalidationInterval` passes. A zero or negative interval remembers nothing: AuthProxy skips the check only for a request carrying a bound tenant-selection cookie for that tenant, and confirmation of a `Route` tenant does not issue one, so without it AuthProxy checks membership again. Without `Selection`, AuthProxy leaves membership to the application.
- **The application:** it must enforce tenant membership on every tenant-scoped operation; Arc's sign-in and role checks do not do that.

## On-behalf sessions

An on-behalf session lets a support person or agent, signed in as themselves, act for one user in one tenant for one issue. It is off until `Cratis:AuthProxy:OnBehalf` is configured; without that section AuthProxy's on-behalf endpoints answer 404.

- **The application decides.** AuthProxy starts a session only after the backend of `OnBehalf:Service` confirms a live grant on `GET /.cratis/on-behalf/grants`, and asks again once its last answer is no longer fresh. An answer stays fresh until the earliest of `OnBehalf:RecheckInterval` (30 seconds by default), the grant's own `validUntil` and the session's expiry. Only an explicit live answer counts; a refusal ends the session, and an error or timeout refuses the request with 503.
- **The application authenticates each callback.** The grant check and both notifications carry a signed `Authorization: Bearer` attestation. Arc's forwarded-request settings do not cover these three calls, so the receiver verifies each one itself: signature against the pinned public keys, issuer, audience, validity period, the purpose that endpoint expects, the method, URL and body hash against the request, and a token identifier not seen before within the token's lifetime. Refuse a call whose attestation is missing or fails any of these. Only then take the represented user, tenant, issue, session identifier and actor from the verified token; the actor is its `act` claim. The actor header on these calls is advisory and may be omitted, and neither it nor the query string or body authenticates anyone.
- **The application keeps a durable record per session.** AuthProxy reports each session to `POST /.cratis/on-behalf/sessions/started` and `POST /.cratis/on-behalf/sessions/ended`. The check before a session starts and every later check are the same signed request, so the verified session identifier is the only thing that tells them apart:
  - For a session identifier the application has never seen, decide on the grant alone and, when the answer is live, durably record the session as pending. AuthProxy issues the session only when the started notification is then acknowledged; record that acknowledged start.
  - For a session identifier already recorded, answer live only while the grant is live and the record shows an acknowledged start that has not ended. Answer not live for one that is still pending or has ended.
  - Keep each record, including an ended one, until the session's `expiresAt` has passed. A record lost earlier makes an ended session look new, and the application would reopen it.
  - Record an end idempotently by session identifier. AuthProxy retries an unacknowledged end notification for up to 24 hours, and several instances can each send it for the same session, so it may arrive more than once or never. Set `OnBehalf:SessionStore: Redis` so every replica refuses an ended session; the default `Local` store covers one replica. Treat `expiresAt` from the started notification as the latest the session can last.
  - With the Redis store, supply `OnBehalf:Redis:ConnectionString` as a secret in the `host:port,ssl=true` form (a `rediss://` URI is refused) and set `OnBehalf:Redis:AllowInsecureConnection` to `false`, because plaintext is otherwise allowed with only a startup warning. Use persistence and the `noeviction` policy.
  - Show a session as ended only after the end succeeded. `503` with `unavailable` means Redis could not confirm it: the session and its cookie remain, so retry. `502` with `ended-not-acknowledged` means the session has ended but the application has not acknowledged the notification.
- **Refuse to issue an account link token during an on-behalf session.** The application issues the token for `/.cratis/link/{scheme}`, and AuthProxy cannot tell whose account it is bound to.
- **Who may act** is limited by `OnBehalf:ActorAuthorization:RequiredClaims`, on top of the deployment's own admission requirements. AuthProxy evaluates those claims when a session is started, not on each request of a running session; ending access during a session is the application's grant answer.
- **What the application receives:** the represented user as the principal and tenant, with the actor and a signed assertion beside them. A path in `AnonymousPaths` is forwarded without the actor or the assertion. Only `OnBehalf:Service`, or the services listed in `OnBehalf:Services`, are reached during a session; a request to any other service is refused with 403. So is a request to a permitted service whose route forwards the signed-in user's access token to the backend: during a session that token is the actor's, and AuthProxy refuses the request instead of forwarding it.
- **Pair forwarded requests with the application's verification.** For the requests AuthProxy forwards during a session, a C# Arc backend turns on both `TrustForwardedIdentityHeaders` and `OnBehalfOf`, the latter with the issuer, audience and public keys matching `OnBehalf:Attestation` (`cratis-arc-host-application` skill, `references/csharp-identity.md`). Until both are on, and whenever the assertion does not verify, Arc rejects the forwarded identity of a request carrying an on-behalf header instead of authenticating it. A backend without such verification must verify the assertion itself before believing either identity header. These settings verify forwarded requests only, not the three callbacks above.
- **Authorization still evaluates the represented user.** A rule about who is acting reads the actor explicitly; see Delegated sessions in this skill.

## Verify

1. Without a credential, a bearer-route path answers 401 and an ordinary path does not reach the application.
2. An issuer token for another tenant, or one missing a required scope, is refused before the application.
3. Forged `x-cratis-tenant-id` and `x-ms-client-principal*` values never survive. On an authenticated request the application sees AuthProxy's values, not the forged ones. On an anonymous path, and on a personal-access-token request, it sees none of these headers.
4. For a service with `Required` verification, a browser caller whose fresh `/.cratis/me` check answers "not authorized", or gets no answer, is not admitted. A remembered positive answer skips the fresh check only for the same account and tenant, while the set of `Required` services is unchanged and the answer has not expired. Every other gate still applies.
5. On a route that accepts personal access tokens, the application refuses a well-formed but unknown or revoked token, and a valid token used for another tenant.
6. A request that skips the proxy cannot reach the application's listener.
7. No path that serves a credential-bearing endpoint appears in `AnonymousPaths`, and none appears in `PassCallerAuthorizationPaths` unless the application authenticates that credential itself.
