<!-- cratis-ai-managed: skills/cratis-chronicle-web-workbench/references/hosting.md -->
# Host and reach the browser Workbench

## Reach it

The Workbench is served by the Chronicle server on the kernel port, which
defaults to **35000**. That port is **TLS**, because HTTP/1.1 and HTTP/2 are
multiplexed on it through ALPN — so the browser URL is `https://<host>:35000/`,
not `http://`. In a non-development build the server refuses to start without a
certificate. Explicit `Tls.Enabled=false` instead serves **private HTTP/2-only
h2c** behind an HTTPS-terminating proxy; it warns at startup. The proxy must
forward **all** traffic over h2c, including Workbench/REST, not HTTP/1.1.
Restrict direct backend access. With authentication enabled, this requires an
external HTTPS authority; the internal OAuth authority and `/connect/token`
are unavailable. The .NET SDK's built-in ClientCredentials mode cannot use that
external authority. For deployment use `cratis-chronicle-deploy-kernel`.

Configuration lives under `Cratis:Chronicle`, bound from a `chronicle.json` at
the host root and from environment variables prefixed `Cratis__Chronicle__`.

| Key | Default | Effect |
| --- | --- | --- |
| `Features:Workbench` | `true` | serves the Workbench |
| `Features:Api` | `true` | serves the HTTP API |
| `Authentication:Enabled` | `true` | token authority, identity endpoints, bootstrap admin |

`Features:Workbench` is ANDed with `Features:Api`. **Setting `Features:Api` to
false silently disables the Workbench**, because the Workbench is nothing but a
client of that API.

Choose `Workbench:BasePath`
(`Cratis__Chronicle__Workbench__BasePath`) behind a path-routed proxy. It prefixes
page assets and API/stream/WebSocket routes, including navigation and Read Models redirects, and accepts stripped or retained prefixes. gRPC clients do not use it. This is explicit configuration, not
`X-Forwarded-Prefix` trust. Leave it empty for a Stage-bundled kernel whose
Workbench page is already rewritten by Stage.

## Choose an application-hosted listener

Choose this when the application hosts its own Workbench with `UseCratisChronicleWorkbench()`. The listener defaults to port `9876` on all interfaces and has no authentication of its own. For local use set `Cratis:Chronicle:Workbench:Address` to `localhost`. For remote use, put the listener behind an authenticating gateway and block direct reachability. `Workbench:Port` configures this standalone listener, not the kernel port.

## The security facts that decide whether to expose it

Read these before putting a Workbench on any reachable network.

- **The application bundle is served anonymously by design.** Static files are
  mapped before authentication so the page loads. The client-side route guard is
  a user-experience affordance, **not an access control**. Authorization happens
  on the API calls the page makes.
- **Turning authentication off removes it everywhere.** With
  `Authentication:Enabled` set to false there is no token authority, no identity
  endpoints, no bootstrap admin user, and every gRPC service and HTTP endpoint
  answers anonymously. Anywhere a network can reach the server, that publishes
  the whole event store to anyone who can open a socket.
- **The Workbench applies no PII masking, field redaction, or data
  classification.** Personal-data protection lives in the kernel's compliance
  layer; the Sequences screen renders whatever event content the API returns.
  Whether an operator sees plaintext personal data depends on the server path,
  not on the UI. Assume they do.
- **Forwarded headers are not trusted unconditionally.**
  `X-Forwarded-For/Proto` is accepted only from loopback by default, or immediate
  proxy addresses configured in `forwardedHeaders.knownProxies/knownNetworks`
  (`Cratis__Chronicle__ForwardedHeaders__KnownProxies__0` and
  `__KnownNetworks__0`). `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` does not widen
  trust. Restrict the proxy subnet, never use a wildcard CIDR, and have the proxy
  **replace** client-supplied headers.
- The health endpoint, the antiforgery probe, the gRPC descriptor-set and
  compatibility calls, the initial-admin-password endpoints, and the gRPC
  `ResetKernelState` call answer anonymously (`[AllowAnonymous]`).
