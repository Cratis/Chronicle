<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/sessions-and-logout.md -->
# Sessions and sign-out

## Contents

- What a caller without a session gets
- Session lifetime
- The identity cookie
- Sign out
- Require a recent sign-in for sensitive paths
- Tell the backend when someone signs in
- Anti-patterns

## What a caller without a session gets

The proxy serves a sign-in or selection page only to a browser that is navigating. Every other caller gets a status code. A refusal of a signed-in caller carries its status for every caller, with the refusal page as the body.

| Situation | Browser navigation | Any other caller (`fetch`, webhook, API client) |
|---|---|---|
| Not signed in, one provider | Redirect to the provider | `401` |
| Not signed in, several providers | The provider-selection page | `401` |
| Signed in, must choose a tenant | The tenant-selection page | `403` |
| Signed in, belongs to no tenant | The no-organization page with `403` | The same `403` response, page included |
| Signed in, lacks a required claim | The not-authorized page with `403` | The same `403` response, page included |
| Signed in, a `Required` service could not be asked | The service-unavailable page with `503` and `Retry-After` | The same `503` response, page included |

- A `503` is an outage, not a refusal: the session is kept and the person is let back in when the service answers again. Do not treat it as signed out.
- A client must read the status, not the body: a `403` or `503` can carry HTML.
- The frontend never receives a login page as the response to a command or query. A `401` there means the session has ended: navigate or reload the page so the browser starts sign-in. See `cratis-arc-react-bind-slice` (identity reference) for the React side.
- An endpoint that must answer callers without a session, such as a webhook receiver, is declared in the service's `AnonymousPaths`. See [services-and-routing.md](services-and-routing.md).
- An HTTP probe is not a navigation: on a protected application path it gets `401`, not a redirect. Probe the management listener instead: see [operations.md](operations.md).

## Session lifetime

Settings under `Cratis:AuthProxy:Session`:

| Setting | Default | Meaning |
|---|---|---|
| `Lifetime` | `12:00:00` | Absolute lifetime. When it elapses the person signs in again at the provider. |
| `SlidingExpiration` | `false` | Whether activity extends the lifetime. Off, so `Lifetime` is a hard bound. |
| `IdentityRevalidationInterval` | `00:10:00` | How long a positive `/.cratis/me` verdict stored with the session is honored before the proxy asks the services again. |
| `IdentityResultCacheDuration` | `00:00:30` | How long the proxy reuses a `/.cratis/me` answer in memory, per person and tenant. Zero turns off this in-memory reuse only; the verdict stored with the session is still honored for `IdentityRevalidationInterval`. |
| `TenantRevalidationInterval` | `00:10:00` | How long a selected tenant is trusted before it is confirmed against the tenants endpoint again. |
| `CookieDomain` | host-only | A parent domain such as `.example.com`, so one sign-in holds on every host under it. Cannot be combined with `SubHost` tenant resolution. |

- Removing a person's access in the application does not take effect on the next request. Both `IdentityRevalidationInterval` and `IdentityResultCacheDuration` let a positive verdict be reused, and neither is an exact deadline. Lower both when the delay is too long; each lapse costs one `/.cratis/me` call per service. To have a `Required` service asked on every request, set both to zero.
- The session cookie is `HttpOnly` and has no persistent expiry: the browser drops it when the browser session ends.
- A provider entry can carry its own `Session` block with `Lifetime` and `SlidingExpiration`. It can only shorten the global policy. Use it for a provider that proves less, such as an e-mail code.

## The identity cookie

By default the proxy writes a readable `.cratis-identity` cookie with the details from `/.cratis/me`.

- It is display data, never a credential. The backend ignores it and the Arc frontend reads identity from `/.cratis/me`.
- Set `Session:EmitIdentityDetailsCookie` to `false` once every frontend reads identity from `/.cratis/me`. The proxy then stops writing it and expires copies that browsers still send.
- The roles of a session come from the sign-in provider's claims. A `roles` field in a service's `/.cratis/me` answer is not added to the session.

## Sign out

Sign-out is a full-page navigation, not a `fetch`:

```html
<a href="/.cratis/logout?redirect=https://www.example.com">Sign out</a>
```

| Session established through | What sign-out ends |
|---|---|
| An OIDC provider that advertises an end-session endpoint | The proxy session and the provider's session. The browser goes through the provider's end-session endpoint and back to `/.cratis/logout/callback`. |
| An OIDC provider without an end-session endpoint, or a session that holds no ID token | The proxy session only. |
| An OAuth provider such as GitHub | The proxy session only. The person stays signed in at the provider, so the next sign-in may complete without asking for credentials. |

- Register `https://<proxy-host>/.cratis/logout/callback` as a post-logout redirect URI at every OIDC provider that supports sign-out through an end-session endpoint.
- `redirect` is an absolute URL or a same-site relative path. An absolute target is accepted when its origin is the proxy's own public origin, a configured service frontend, or listed in `Logout:AllowedRedirectOrigins`. Each entry there is an origin with no path, such as `https://www.example.com`.
- A missing or refused `redirect` falls back to `/`.
- The endpoint is anonymous. It works when the session is already invalid.
- Sign-out deletes the proxy's own cookies. A cookie the application or an earlier ingress set survives unless it is listed under `Logout:AdditionalCookies` with its exact `Name` and, for a cookie scoped to a parent domain, its `Domain`.

## Require a recent sign-in for sensitive paths

A valid session does not prove the person signed in recently. Declare how old the sign-in may be per path on a service:

```json
"Services": {
  "main": {
    "FreshAuthentication": [
      { "Path": "/admin", "Prefix": true, "MaxAge": "00:15:00" }
    ]
  }
}
```

| Caller whose sign-in is older than `MaxAge` | Response |
|---|---|
| A browser `GET` navigation | Redirect to sign in again with the same provider, then back to the page. |
| Any other request | `401` with a `WWW-Authenticate` challenge carrying `insufficient_user_authentication`. The request is not replayed; the client decides whether to retry after the person has signed in again. |

- `Path` is matched against the path the backend receives. With `StripPathPrefix` on a service routed by `/reporting`, write `/admin`; with the prefix kept, write `/reporting/admin`. A rule written the other way never matches and the path goes unprotected.
- `Prefix: true` also covers every path below it.
- A rule that lists `Methods` also requires `FreshAuthenticationMethodOverrideUnsupported: true` on the service, or the proxy refuses to start. Set it only when the backend honors no HTTP method override. Otherwise leave `Methods` out so the rule covers every method.
- It works for sessions from an OIDC provider or an e-mail code (`Type: Code`). A session from an OAuth provider such as GitHub cannot prove when the person signed in, so a path with a rule answers `403` for it. Do not put a rule on a service whose users sign in through an OAuth provider.
- A bearer-token or machine caller, and a person acting on behalf of someone else, cannot prove a fresh sign-in either: a path with a rule answers `403` for them.
- Use it instead of shortening the whole session.

## Tell the backend when someone signs in

Use it for "last active", "returning user" and work started on first use. `Services:<name>:SignInCallback` has the proxy call the service's backend, in the background, without delaying the browser:

```json
"SignInCallback": { "Path": "/internal/sign-in", "Secret": "<from a secret store>" }
```

| Setting | Default | Meaning |
|---|---|---|
| `Path` | required | A path on the service's `Backend`, starting with one `/`, without host or query. A service without a backend cannot receive the callback. |
| `Interval` | `12:00:00` | The least time between two `Returned` callbacks for the same person and service. |
| `Timeout` | `00:00:05` | How long the proxy waits for the answer. At most one minute. |
| `Secret` | empty | Sent in a header so the receiver can tell the proxy from any other caller on its network. |

| Kind | When |
|---|---|
| `SignedIn` | A sign-in at a provider completes for the service. |
| `Returned` | An existing browser session makes a request to the service and no callback was sent for that person and service within `Interval`. A `SignedIn` starts the interval, so the request that follows a sign-in is not a `Returned`. |

Bearer and machine callers, unauthenticated requests and refused requests never produce a callback. When sign-in completes on a shared callback host that matches no service, no `SignedIn` is sent; the person's first request to the service reports `Returned` instead.

**The call.** One `POST` to `Path` with `Content-Type: application/json`. Any `2xx` counts as accepted and the response body is ignored.

```json
{
  "kind": "SignedIn",
  "subject": "134365",
  "name": "Ada Lovelace",
  "email": "ada@example.com",
  "identityProvider": "github",
  "tenant": "acme",
  "occurred": "2026-11-03T09:00:00+00:00"
}
```

- `tenant` is left out when no tenant resolved. `name` and `email` are empty strings when the provider gave none. The other fields are always present.
- `x-cratis-sign-in-callback` carries the kind. It is not a credential.
- `x-cratis-sign-in-callback-secret` carries `Secret`, only when one is configured.
- The person's identity headers (`x-ms-client-principal` and its `-id` and `-name`), the tenant headers (when a tenant resolved) and the service headers are sent as on a forwarded request. `subject` is the principal ID. Compare it with the decoded `x-ms-client-principal-id` value, not with the raw header: an ID that is not printable US-ASCII travels in that header in RFC 8187 form (`UTF-8''` followed by percent-encoded UTF-8).

**Delivery is best-effort.** A failed, timed-out or refused callback is logged and not retried, a full queue drops callbacks, and a restart loses the queued ones. Each proxy instance tracks `Interval` in memory, so several instances or a restart can send the same `Returned` again. A callback can also arrive after the person's request, or never.

Default receiver:

1. Reject a missing or wrong `x-cratis-sign-in-callback-secret` first, compared in constant time. Also keep the backend reachable from the proxy only.
2. Store `occurred` per person (and tenant) only when it is later than the stored value, so a late or repeated callback never moves activity backwards.
3. Answer `2xx` quickly and do slow work elsewhere.
4. Work that must happen exactly once per person (a welcome message, creating a profile) goes through the application's normal authenticated path, guarded so a second attempt does nothing. The callback only makes it happen sooner; a lost callback must not leave it undone.

Avoid:

- Using the callback as a gate. It is a notification: admission stays with [required claims and `/.cratis/me`](admission.md).
- Making a request wait for, or depend on, its callback.
- Trusting the `x-cratis-sign-in-callback` header alone as proof of the sender.
- A per-request "last seen" write in application middleware as a substitute.
- Expecting `Interval` to be exact, or counting callbacks as a count of sign-ins.

## Anti-patterns

- Calling `/.cratis/logout` with `fetch`. The redirects to the provider need a navigation.
- Following a `401` from a command or query as if it were a redirect, or expecting a login page in the response.
- Reading `.cratis-identity` to make an authorization decision.
- A very short `Session:Lifetime` to protect one sensitive operation. Use `FreshAuthentication` on that path.
- Expecting a removed person to be locked out on the next request while `IdentityRevalidationInterval` or `IdentityResultCacheDuration` still lets the earlier verdict be reused.
