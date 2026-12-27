<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/services-and-routing.md -->
# Services and routing

## Contents

- One service
- Several services behind one sign-in
- Limit which paths are forwarded
- What the backend receives
- The caller's Authorization header
- Machine callers
  - Client credentials the application verifies
- Provider tokens for background work
- Live connections, replicas and gRPC
- Anti-patterns

## One service

A service is an entry under `Cratis:AuthProxy:Services` with a `Backend`, a `Frontend`, or both.

```json
"Services": {
  "main": {
    "Backend": { "BaseUrl": "http://backend:8080/" },
    "Frontend": { "BaseUrl": "http://frontend:3000/" }
  }
}
```

| Request | Goes to |
|---|---|
| `/api/...` | The backend |
| Everything else | The frontend |

- A single service that declares neither `Hosts` nor `PathPrefix` receives every request. No routing header is needed.
- A service with only a `Backend` receives every path on that route, so a backend that also serves the frontend's static files is declared with `Backend` alone.
- The proxy's own endpoints (`/.cratis/login`, `/.cratis/logout`, `/.cratis/select-tenant` and the others it answers itself) are never forwarded.

## Several services behind one sign-in

With more than one service, each request has to name its service, except that one service without `Hosts` and `PathPrefix` can set `"Default": true` to receive the rest. Pick one way per service:

| Way | Declare | Use when |
|---|---|---|
| Host | `"Hosts": [ "portal.example.com" ]` | Each application has its own host. The default for separate applications. |
| Path prefix | `"PathPrefix": "/reporting"` | Several applications share a host. |
| Header or query parameter | Nothing in the proxy; the client sends `x-cratis-microservice: <service>` | Several Arc backends serve one frontend. |

- **Path prefix.** By default the service receives the path as requested and serves itself under the prefix. With `"StripPathPrefix": true` the prefix is removed and sent in `X-Forwarded-Prefix`. A `PathPrefix` cannot be `/api` or below it.
- **Header.** An Arc frontend sends `x-cratis-microservice` on HTTP requests, and as a query parameter on WebSocket and server-sent-event connections, when its `microservice` is set. See `cratis-arc-react-bind-slice` for the frontend setting. A service that has only a `Backend` and is selected this way receives `/api/...` only.
- A browser cannot put a header on a page navigation. A service whose pages a person opens directly needs a host or a path prefix.
- A sign-in on one host is not valid on another unless `Session:CookieDomain` is set. See [sessions-and-logout.md](sessions-and-logout.md).

## Limit which paths are forwarded

Both lists belong to a service. Each entry is `{ "Path": "...", "Match": "Prefix" | "Exact", "Methods": [ ... ] }`; `Match` defaults to `Prefix` and an empty `Methods` matches every method.

| Setting | Effect | Use when |
|---|---|---|
| `DeniedPaths` | A matching path is never forwarded, also for a signed-in caller. It answers `404`. | The application has internal endpoints that must not be reachable from outside: diagnostics, an OpenAPI document. |
| `ForwardedPaths` | When the list has entries, only matching paths are forwarded. | Only a small surface of the service is exposed. |

- A matching deny rule always wins.
- Paths here are relative to the service, after `StripPathPrefix` has removed the prefix. `AnonymousPaths` entries are the public path, before stripping.
- `/` is valid only with `"Match": "Exact"`.
- `AnonymousPaths` opens paths to callers without a session. That decision, and bearer routes, are covered in `cratis-arc-authorize-request` (`references/authproxy.md`).

## What the backend receives

| Header | Content |
|---|---|
| `x-ms-client-principal`, `x-ms-client-principal-id`, `x-ms-client-principal-name` | The authenticated caller. Arc reads these once it trusts forwarded identity. |
| `x-cratis-tenant-id` | The tenant the proxy resolved. |
| `x-cratis-microservice` | The service that routing selected as the destination. Not the value the caller sent. |

- The proxy removes every copy of these headers that the caller sent.
- `Tenant-ID` and `Service-ID` carry the same values and are deprecated. Read the `x-cratis-` names.
- On a bearer route the backend also receives `x-cratis-token-scope` (the granted scopes, space-separated) and `x-cratis-token-client-id` (the client the token was issued to). The client id is what the client asserts; a public client cannot prove which program uses it.
- On an anonymous path the proxy forwards no identity at all, also for a signed-in caller.

## The caller's Authorization header

A request authenticated by the proxy session has the `Authorization` header the caller sent removed. A request with both a bearer token and the session cookie is refused: `401` on an ordinary protected path, `400` on a bearer route. A client sends one or the other.

| The backend needs | Set on the service |
|---|---|
| Only to know who the caller is | Nothing. The identity headers are enough. The default. |
| To call a downstream API as the signed-in person (Microsoft Graph, another API through the on-behalf-of flow) | `"AccessToken": { "Scopes": [ "api://reporting/access_as_user" ] }` |
| A non-bearer `Authorization` header the caller sent, unchanged | `"CallerAuthorizationHeader": "Forward"`. It never lets a bearer token through beside the session cookie. |

With `AccessToken` the proxy obtains a token for the backend's audience and forwards it as `Authorization: Bearer <token>`. It requires `Scopes` or `Resource`, a `Backend` on the service, and a provider that issues refresh tokens: OIDC (request `offline_access`), or OAuth with `"KeepTokens": true`. An OAuth token keeps the permissions granted at sign-in; the proxy does not send `Scopes` or `Resource` to that provider.

## Machine callers

| Situation | Use |
|---|---|
| An authorization server already issues tokens for the callers | A bearer route on the service. The default. See `cratis-arc-authorize-request` (`references/authproxy.md`). |
| The application owns its client ids and secrets and there is no authorization server | `ClientCredentials` on the service: the proxy issues tokens at `POST /.cratis/token`. See below. |

### Client credentials the application verifies

```json
"Services": {
  "main": {
    "Backend": { "BaseUrl": "http://backend:8080/" },
    "ClientCredentials": { "RoutePrefix": "/api", "VerificationPath": "/.cratis/client-credentials/verify" }
  }
}
```

| Property | Default | Meaning |
|---|---|---|
| `RoutePrefix` | `/api` | The paths the issued tokens are valid on. It is matched against the path the client sends, before `StripPathPrefix` applies: a service with `PathPrefix: /reporting` uses `/reporting/api`. |
| `VerificationPath` | `/.cratis/client-credentials/verify` | The endpoint the application serves to check a client id and secret. A relative value resolves against `Backend:BaseUrl`; an absolute `http` or `https` URL is used as it is. |
| `RefreshTokenFamilyLifetime` | `30.00:00:00` | How long refresh tokens from one grant keep working. Must be greater than zero. |

The service needs a `Backend`. The application stores and verifies the secrets; the proxy only issues and validates the tokens.

**1. The client asks for a token.** `POST /.cratis/token` with a form-encoded body:

- `grant_type=client_credentials`
- `client_id` and `client_secret`, in the body. An `Authorization: Basic` header is not read.
- `service=<service key>`, required only when more than one service has `ClientCredentials`

**2. The proxy asks the application.** It sends `POST` to `VerificationPath` with this JSON body, and the status of the answer decides:

```json
{ "service": "main", "routePrefix": "/api", "clientId": "orders-importer", "clientSecret": "<secret>" }
```

| The application answers | The client gets from `/.cratis/token` |
|---|---|
| `2xx` | `200` with `access_token`, `token_type: "Bearer"`, `expires_in` and `refresh_token`. |
| `4xx` | `401` with `error: "invalid_client"`. |
| `5xx`, or the connection fails (refused, unresolved host) | `502` with `error: "server_error"`. |
| Nothing within ten seconds | The token request fails as a server error without this body. Do not rely on its exact status. |

- Answer `4xx` only for credentials that are wrong, and `5xx` when the credential store cannot be read. The client then sees an outage as an outage.
- Answer well within ten seconds, and fail fast with `5xx` when a dependency is slow. A client should treat a `5xx` answer from `/.cratis/token` as an outage and retry later, whatever its body.
- Compare the secret in constant time against a stored hash, and never log the request body.
- The endpoint receives secrets. Make it reachable from the proxy only, and list its path in the service's `DeniedPaths` so the proxy never forwards a public request to it.

**3. The client calls the API** with `Authorization: Bearer <access_token>`. The token is valid only on the service and `RoutePrefix` it was issued for, and is refused everywhere else. It expires after one hour, or at the end of `RefreshTokenFamilyLifetime` when that comes first: `expires_in` is then shorter than an hour, so read it instead of assuming 3600.

**4. The client renews** with `POST /.cratis/token`, `grant_type=refresh_token` and `refresh_token=<token>`. The answer has the same shape, with a new refresh token.

- A refresh does not call the application again. Rotating or deleting a client's secret does not stop its refresh tokens, and there is no revocation list. Set `RefreshTokenFamilyLifetime` to the longest time a removed client may keep its access.
- Refreshing never extends `RefreshTokenFamilyLifetime`, which is counted from the original grant. After it, `/.cratis/token` answers `401` with `error: "invalid_grant"` and the client sends its credentials again.
- Treat a refresh token as a secret of the same weight as the client secret.

**Tenant.** A machine client has no tenant unless the application names one. Return `{ "tenant": "<value>" }` from the verification endpoint and the token carries it as the claim `cratis/tenant`. Resolve it with a `Claim` strategy:

```json
"TenantResolutions": [
  { "Strategy": "Claim", "Options": { "ClaimType": "cratis/tenant" } }
]
```

Default: return the tenant's own id (its key under `Tenants`), and list that same id in the tenant's `SourceIdentifiers`.

```json
"Tenants": { "tenant-a": { "SourceIdentifiers": [ "tenant-a" ] } }
```

- Answer with `Content-Type: application/json`. A body of any other type is ignored and the token carries no tenant.
- The `Claim` strategy looks the value up in `SourceIdentifiers`; a tenant's id is not matched unless it is listed there.
- On routes that enforce credential binding, AuthProxy also compares the tenant value the verification endpoint returned with the resolved tenant ID, ignoring case. A returned value that resolves only through an alias (a `SourceIdentifiers` entry that differs from the tenant ID) is refused with `403`. So is a credential bound to a different tenant than the one the request addresses by host, route or a `Specified` strategy.
- Decide the tenant from the stored client record. Never take it from a header or body value the client sent.

See [tenant-resolution.md](tenant-resolution.md).

**More than one replica.** The tokens are protected with the proxy's key ring. Without a shared, persisted key ring a token issued by one replica is refused by another, and every restart invalidates every token. See [operations.md](operations.md).

**Both kinds on one prefix.** A bearer route may share a prefix with client credentials only when its `PathPrefix` is exactly the service's `ClientCredentials:RoutePrefix`. No other overlap is allowed.

## Provider tokens for background work

`AccessToken` only runs on a live proxied request. When work without a browser request must act as the signed-in person at the identity provider itself (a job writing to GitHub so GitHub shows the real author), use provider token grants. Both switches are off by default:

- `"KeepTokens": true` on the OAuth provider keeps the refresh token the provider issued at sign-in, encrypted, under the person's canonical subject. For GitHub only a GitHub App with expiring user tokens issues one; a classic OAuth App keeps nothing.
- `Cratis:AuthProxy:ProviderTokenGrants:Clients` lists each allowed service with `ClientId`, `ClientSecret` (inject it from a secret store) and the `Providers` it may ask for. With no clients the endpoint does not exist.

The service posts a form with `client_id`, `client_secret`, `provider` and `subject` to `POST /.cratis/provider-tokens` and gets a fresh access token (`200`); use it straight away and do not store it. The refresh token never leaves AuthProxy. Handle `404 no_token` (no live session holds a token; tokens sit in the distributed cache, in memory by default, so a restart drops them) and `410 token_rejected` (the person must sign in again) as ordinary outcomes; `403 access_denied` means the provider is unknown, keeps no tokens or is not allowed for the client, and `503 provider_unavailable` is retryable. Restrict the endpoint to the cluster network at the ingress.

## Live connections, replicas and gRPC

- **Idle limit.** `ActivityTimeout` is how long a request, WebSocket or server-sent-event stream may stay silent before the proxy cuts it. The default is five minutes. Set it at the root (`Cratis:AuthProxy:ActivityTimeout`), on a service, or on its `Backend` or `Frontend`; the most specific value wins.
- **Observable queries.** A live query that stays quiet longer than the limit is cut and the client reconnects. Raise the limit on that service when the reconnects are a problem, and raise the idle limit of whatever sits in front of the proxy as well: the shortest limit on the path wins.
- **A stream is authorized when it opens.** A person whose access is removed keeps an open stream until it closes.
- **Sticky routing.** `StickyRouting` on a `Backend` pins each browser to one replica. Use it only when the backend keeps per-replica caches. It is a cache hint, not a security boundary.
- **gRPC.** A gRPC backend needs `"Protocol": "Http2"` on its `Backend`. Behind an ingress that terminates TLS the proxy also needs its `GrpcListener`.

## Anti-patterns

- Routing page navigations by `x-cratis-microservice`. A navigation carries no custom header; use `Hosts` or `PathPrefix`.
- Reading `Tenant-ID` or `Service-ID` in new backend code.
- Forwarding a token from the browser so the backend can call a downstream API. Use `AccessToken`.
- Hiding an internal endpoint by leaving it out of the frontend. Declare it in `DeniedPaths`.
- Sending a bearer token and the session cookie on the same request.
- Treating `x-cratis-token-client-id` as proof of which program is calling.
