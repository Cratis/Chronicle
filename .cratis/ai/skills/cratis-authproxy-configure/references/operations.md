<!-- cratis-ai-managed: skills/cratis-authproxy-configure/references/operations.md -->
# Running AuthProxy in production

## Contents

- Production checklist
- Data protection key ring
- Behind an ingress or load balancer
- Health probes
- The hop to the backend
- Replace the built-in pages
- Telemetry
- Anti-patterns

## Production checklist

1. Run the `cratis/authproxy` image with a pinned version tag.
2. Supply every secret (client secrets, signing keys, connection strings) from a secret store. Every setting has an environment-variable form: `Cratis:AuthProxy:Session:Lifetime` is `Cratis__AuthProxy__Session__Lifetime`.
3. Persist and share the data protection key ring.
4. Declare the ingress in front of the proxy as a trusted proxy.
5. Enable the management listener and point liveness and readiness probes at it.
6. Make the backend reachable only from the proxy, and sign the identity the proxy forwards.
7. Leave `Cratis:AuthProxy:Profile` unset. `LocalDevelopment` is for a developer machine only.

## Data protection key ring

The proxy encrypts its session cookie, its sign-in cookies and every token it issues with a key ring. Without a persisted, shared key ring:

- every restart signs everyone out, and
- with more than one replica, a request that lands on another replica cannot read the session, so people are signed out at random.

| Store | Use when | Setting |
|---|---|---|
| File system (default) | One instance, or replicas sharing a persistent volume. | `DataProtectionKeysPath`: a directory on a persistent volume, mounted at the same path in every replica. |
| Azure Blob Storage | The proxy runs on Azure and no volume should be managed. | `DataProtection:Store` = `AzureBlob`, `DataProtection:AzureBlob:BlobUri` |
| Redis | Redis is already running, or the proxy runs outside Azure. | `DataProtection:Store` = `Redis`, `DataProtection:Redis:ConnectionString` |

- With no path and no store, ASP.NET Core uses its per-machine default, which replicas do not share and a replaced container loses. That is acceptable only on a developer machine.
- Azure Blob Storage authenticates with the managed or workload identity of the proxy; there is no secret to configure. The container must exist, and the identity needs read and write access to the blob.

## Behind an ingress or load balancer

The proxy learns the public scheme and the client address from `X-Forwarded-Proto` and `X-Forwarded-For`. It believes those headers only from peers declared in `Ingress:TrustedProxies`. With an empty list they are ignored from everyone.

```json
"Ingress": {
  "TrustedProxies": [ "10.0.0.0/8" ],
  "ForwardLimit": 1
}
```

- Each entry is an IP address or a CIDR range. Declare the addresses the proxy sees as its peer, not the addresses of users.
- `ForwardLimit` is the number of proxies a request passes through before it reaches the proxy. Set it when there is more than one.
- When TLS ends at the ingress and the ingress is not declared, the proxy sees plain HTTP: session cookies are written without `Secure`, the public origin used for sign-out is wrong, and bearer routes refuse every request.
- A sign-in callback sets several cookies in one response. Behind ingress-nginx, raise `proxy-buffer-size` to `16k`; the default of `4k` can answer `502` on the callback.

## Health probes

The public port serves no health endpoint: a probe at a protected application path without a session gets `401`. Enable the management listener:

```json
"Management": { "Port": 9110 }
```

| Path | Answers |
|---|---|
| `/health/live` | `200` while the proxy is serving requests. Use for liveness. |
| `/health/ready` | `200` when this instance can serve traffic, `503` when it cannot. Use for readiness. |

- `Port` is required; there is no default port.
- The listener binds `127.0.0.1` by default, which only a process in the same pod or container reaches. A Kubernetes `httpGet` probe connects to the pod's IP, not to loopback: use an `exec` probe that runs inside the container, or set `BindAddress` to an address the kubelet reaches and restrict who else can reach the port.
- Readiness checks the key ring. It calls no backend, so a backend outage does not take the proxy out of rotation.
- The health paths exist only on the management port. With the listener enabled they answer `404` on the public port.

## The hop to the backend

The backend trusts whatever arrives in the identity headers, so two things have to hold:

1. **Nothing reaches the backend around the proxy.** Restrict the backend's listener to the proxy at the network level.
2. **The backend can tell that the proxy wrote the headers.** Sign the forwarded identity: a `ForwardedIdentity` block on the service (`Audience`, `KeyId`, and `SecretBase64` from a secret store) and the matching verifier in the backend. See `cratis-arc-host-application` (identity reference) for the backend side and [aspire.md](aspire.md) for the one-call pairing.

Outside the `LocalDevelopment` profile a signed hop requires an HTTPS backend URL and a client certificate under `BackendTls`:

```json
"BackendTls": {
  "ClientCertificate": {
    "CertificatePath": "/run/authproxy/backend/client.crt",
    "KeyPath": "/run/authproxy/backend/client.key"
  },
  "TrustedCertificateAuthoritiesPath": "/run/authproxy/backend/ca-bundle.crt"
}
```

- `TrustedCertificateAuthoritiesPath` is optional. When set, it replaces the system roots for backend hosts.
- A configured client certificate is also offered to the HTTPS hosts of `Link:ExchangeUrl`, `SignIn:NotifyUrl`, `Invite:StageUrl` and `Invite:ExchangeUrl`, even without signing or `RequireTlsOnIdentityHops`. Matching is by hostname only: give an endpoint that must not receive the certificate its own hostname.
- `BackendTls:RequireTlsOnIdentityHops: true` requires HTTPS on every hop that carries identity, also without signing. It defaults to `false`.
- `Profile: LocalDevelopment` lets a signed hop use plain HTTP and no client certificate; with `RequireTlsOnIdentityHops`, plain HTTP only to a loopback address. It never belongs in a deployed environment.

## Replace the built-in pages

The proxy ships pages for provider selection, tenant selection and errors. To replace them, mount a directory into the container and set `Cratis:AuthProxy:PagesPath` to the mount path. A file with the name of a built-in page replaces it:

| File | Shown when |
|---|---|
| `select-provider.html` | A person must choose a sign-in provider. |
| `select-tenant.html` | A person must choose a tenant. |
| `not-authorized.html` | A signed-in person lacks a required claim. |
| `403.html` | The application's identity verdict refused the person. |
| `no-organization.html` | A signed-in person belongs to no tenant. |
| `tenant-not-found.html` | Tenant verification did not confirm the tenant. |
| `service-unavailable.html` | A `Required` service or the tenants endpoint could not answer. |

## Telemetry

The proxy exports OpenTelemetry traces, metrics and logs over OTLP to the address in `OTEL_EXPORTER_OTLP_ENDPOINT`. A signal-specific variable such as `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` sets the address for that signal alone. Nothing is exported while none of them is set.

## Anti-patterns

- More than one replica, or a platform without persistent disks, and no shared key ring.
- A liveness or readiness probe on the public port.
- An ingress that terminates TLS and is not declared in `TrustedProxies`.
- The `latest` image tag in a deployed environment.
- `Profile: LocalDevelopment` outside a developer machine.
- A backend that is reachable from the network without going through the proxy.
