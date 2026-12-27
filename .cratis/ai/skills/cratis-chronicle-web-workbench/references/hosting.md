<!-- cratis-ai-managed: skills/cratis-chronicle-web-workbench/references/hosting.md -->
# Host and reach the browser Workbench

## Contents

- Reach it
- Sign in
- Serve it under a path prefix
- The security facts that decide whether to expose it

## Reach it

The kernel serves the Workbench itself, on the same TLS port its clients use
(default **35000**), so the URL is `https://<host>:35000/`, never `http://`. A
development image generates a self-signed certificate; accept the browser
warning once. A production image needs a real certificate.

Two kernel feature flags decide whether the Workbench is served. Both default
to `true`.

| Kernel setting | Environment variable | Effect |
| --- | --- | --- |
| `features.workbench` | `Cratis__Chronicle__Features__Workbench` | Serves the Workbench |
| `features.api` | `Cratis__Chronicle__Features__Api` | Serves the HTTP API the Workbench calls |

The Workbench is served only when both are `true`. **Turning `features.api`
off silently removes the Workbench**, because the page is only a client of that
API.

Certificates, running the kernel behind an HTTPS proxy, forwarded-header trust
and authentication settings are kernel deployment topics; the
`cratis-chronicle-deploy-kernel` skill teaches them. For a proxied browser, disable response buffering for server-sent events and allow WebSocket upgrades.

## Sign in

An unauthenticated browser is sent to the sign-in page.

- **Development image:** user `admin`, password `ChangeMeNow!`. These are for a
  local, loopback-only kernel. Never expose a development image.
- **Production image:** there is no default password. Until the administrator
  (default user name `admin`) has a password, the Workbench shows a setup page
  that asks for a new password, its confirmation and a setup token. The token
  is the one the operator configured for the kernel, or otherwise the one the
  kernel wrote to its log at first start. Treat that token and those logs as
  credentials. A deployment can instead preconfigure the administrator
  password, which skips the setup page. Afterwards sign in normally and add
  further users on the **Users** screen.

Repeated failed sign-ins are throttled by two counters: one per user name and one per user name and address. Passwords
need at least eight characters.

When the kernel is configured to trust a reverse proxy for HTTP sign-in, the
proxy owns sign-in. The Workbench then shows neither its password form nor the
setup page; a browser without a valid proxy session is sent back through the
proxy, or offered a **Sign in** button that does so. Fix a sign-in failure at
the proxy, not in the Workbench. `cratis-chronicle-deploy-kernel` covers
configuring that mode.

## Serve it under a path prefix

Set the kernel's `workbench.basePath`
(`Cratis__Chronicle__Workbench__BasePath`) behind a path-routed proxy. It
prefixes the page assets and the API, stream and WebSocket routes, and works
whether the proxy strips or keeps the prefix. gRPC clients do not use it. It is
explicit configuration; the kernel does not trust an `X-Forwarded-Prefix`
header. Leave it empty for a kernel bundled by Stage, whose Workbench page
Stage already rewrites.

## The security facts that decide whether to expose it

Read these before putting a Workbench on any reachable network.

- **The page bundle is served without authentication.** Static files load
  before sign-in so the page can render. The route guard in the page is a
  convenience, **not an access control**. Authorization happens on the API
  calls the page makes.
- **Turning kernel authentication off removes it everywhere.** There is then no
  sign-in, no users, and every gRPC service and HTTP endpoint answers
  anonymously. On any reachable network that publishes the whole event store.
- **The Workbench masks nothing.** There is no field redaction or data
  classification in the browser; the Sequences screen renders whatever event
  content the API returns. Assume an operator sees plaintext personal data.
- **A few endpoints answer without authentication by design:** the health
  endpoints, the antiforgery and sign-in-mode probes, the client compatibility
  check, the connection count and connection reservation calls that client
  load balancing uses, the first-run administrator setup, the
  reset-kernel-state call (which does nothing outside a development image),
  and the federation enrollment endpoints (fetch the authority certificate,
  redeem an enrollment, renew a certificate). The enrollment endpoints are
  rate limited per source and size limited; redeeming needs an enrollment
  token and renewing needs the certificate being renewed. Federation pull and
  serve also skip token authentication; peers present a client certificate on
  the federation port. Keep them reachable
  only for peers that federate.

Before exposing a route, verify that the page loads and that an unauthenticated
request to a protected API is denied.
