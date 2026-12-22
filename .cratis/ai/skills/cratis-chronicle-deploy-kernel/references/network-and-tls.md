<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/network-and-tls.md -->
# Ports, TLS, proxies and health probes

## Contents

- Ports
- TLS on the kernel port
- Your own certificate in development
- Certificate renewal
- Run behind an HTTPS proxy
- Trust forwarded headers
- Health probes
- Message size limits
- Encryption certificate

Setting names are written as they appear in `chronicle.json`. The environment
form is `Cratis__Chronicle__` plus the path with `__` between segments, such as
`Cratis__Chronicle__Tls__CertificatePath`.

## Ports

| Port | Setting | Carries | Expose to |
| --- | --- | --- | --- |
| 35000 | `port` | gRPC for clients, plus the Workbench, REST API, sign-in and token endpoints and health | Clients and operators |
| 11111 | `clustering.siloPort` | Orleans silo-to-silo traffic | Other kernel nodes only |
| 30000 | `clustering.gatewayPort` | Orleans gateway | Other kernel nodes only |
| 27017 | none | MongoDB bundled in the full development image | The developer's machine only |
| unset | `health.port` | Optional dedicated health listener | The orchestrator only |
| 35100 | `federation.port` | Federation listener, only when `federation.enabled` | Peer kernels only |

One TLS port serves everything: HTTP/2 for gRPC and HTTP/1.1 for the browser
and REST, chosen per connection. Publish only 35000 from a single-node kernel.
`bindTimeout` (30 seconds) bounds how long startup waits to bind the port.

## TLS on the kernel port

| Setting | Default | Meaning |
| --- | --- | --- |
| `tls.enabled` | `true` | Serve HTTPS on the kernel port |
| `tls.certificatePath` | unset | PFX (PKCS#12) file with the private key and chain |
| `tls.certificatePassword` | unset | Password of that file |

- With a certificate, the kernel serves HTTPS with it.
- Without a certificate, a development image generates a self-signed one in
  memory; a production image **refuses to start**. A missing or invalid
  certificate never downgrades to HTTP.
- Mount the PFX read-only and supply the password from a secret. Clients must
  trust the issuing certificate authority; connecting with TLS validation
  switched off is for local development only.

## Your own certificate in development

Keep the certificate the development image generates. Supply your own only to
test certificate trust or to connect through a custom host name.

1. Create a PFX with a private key and a password.
   `dotnet dev-certs https -ep ./chronicle-dev.pfx -p <password>` exports the
   .NET development certificate, which is for `localhost`. For any other host
   name, create a self-signed certificate that lists every name and address
   clients connect with as subject alternative names, and export it to PFX.
2. Mount the file read-only into the container, and set `tls.certificatePath`
   to the path inside the container and `tls.certificatePassword`.
3. Trust the certificate on every machine, and in every container, whose
   clients must validate it. Exporting does not establish trust:
   `dotnet dev-certs https --trust` trusts the .NET development certificate on
   that one machine; import any other certificate into the operating system's
   trust store.

- A custom host name must also resolve to the kernel; the certificate does not
  configure name resolution.
- A client validation error after this means a host name missing from the
  certificate, expired dates or a missing trust entry; re-exporting the PFX
  fixes none of them.
- Never use such a certificate, or its password, outside development, and keep
  both out of source control.

## Certificate renewal

Renew the TLS certificate by replacing the file at `tls.certificatePath`; no
restart is needed. A background refresher checks the file every 30 seconds,
never on a TLS handshake. On reload it logs `TLS certificate reloaded from disk`
with the subject, thumbprint and expiry. New connections get the new certificate;
open connections keep the one they started with.

- Keep the same password. `tls.certificatePassword` is read only at startup,
  so a new password needs a restart.
- Keep the `serverAuth` and `clientAuth` usages. A renewal that drops
  `clientAuth` loads without complaint and then breaks cluster connections.
- A bad file never replaces a good one; the current certificate stays in use.
  A file that cannot be read (missing, no permission) logs one error per run
  of failures. A file that reads but is not a valid PFX for the password (half
  written, wrong password) logs one error for that content; the next change is
  tried again.
- In Kubernetes, mount the whole Secret as a directory, or select keys with
  `items`. A Secret mounted with `subPath` is never updated, so the renewal
  never reaches the kernel. Allow about a minute for the kubelet to sync.
- A kernel that does not detect a renewal delivered through a symbolic link,
  which is how a Secret volume updates, needs a restart to serve it even though
  Kubernetes updated the volume. Run the latest kernel release to avoid this.
- Only the TLS certificate reloads. The encryption certificate never does;
  see Encryption certificate below.

## Run behind an HTTPS proxy

Use this only when a TLS-terminating proxy fronts a private kernel port. Set
`tls.enabled` to `false`. The kernel then serves **cleartext HTTP/2 only** and
warns at startup.

- The proxy must forward all traffic, including Workbench and REST, over
  cleartext HTTP/2. A proxy that forwards HTTP/1.1 does not work.
- Block every direct route to the kernel port. Never publish it.
- With authentication on, an external HTTPS `authentication.authority` is
  required; startup fails without it. The kernel's own token endpoint is not
  served in this mode, so a client that obtains its token from the kernel
  through client credentials cannot connect. Callers must bring a bearer token
  from the external authority. Workbench sign-in with a cookie still works.
- A health probe on the main port must speak HTTP/2; a dedicated health port
  is usually simpler.

## Trust forwarded headers

The kernel accepts `X-Forwarded-For` and `X-Forwarded-Proto` only from
loopback. To trust a proxy on another address, list its **immediate** source
address or network:

| Setting | Environment form |
| --- | --- |
| `forwardedHeaders.knownProxies` (addresses) | `Cratis__Chronicle__ForwardedHeaders__KnownProxies__0` |
| `forwardedHeaders.knownNetworks` (CIDR ranges) | `Cratis__Chronicle__ForwardedHeaders__KnownNetworks__0` |

List the proxy's addresses, not the clients'. Never use a wildcard range. The
proxy must **replace** client-supplied forwarded headers, or callers can forge
them. `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` does not widen the trust. A
kernel published directly needs none of this.

## Health probes

| Path | Answers 200 when | Use for |
| --- | --- | --- |
| `/health/live` | The listener accepts requests, even during startup | Startup and liveness probes |
| `/health/ready`, `/health` | No check reports unhealthy. Checks report unhealthy, for example, until startup completes, once shutdown begins, and on MongoDB while no server is connected. A degraded check, such as an overloaded kernel, a recorded storage authorization failure or MongoDB without a writable server, still answers 200 and names the status in the body. An unhealthy check answers 503. With lease standby on, also 200 with the body `Standby` while the kernel waits for the lease and starts, unless another check is unhealthy; it serves nothing yet | Readiness and traffic gating |

`healthCheckEndpoint` (default `/health`) moves all three paths together.

The readiness body is plain text with the combined status only: `Healthy`,
`Degraded`, `Unhealthy` or `Standby`. It does not name the check behind it;
only an overloaded kernel adds its reason on a second line. The HTTP code
follows that combined status, not one check: 503 when any check is unhealthy,
otherwise 200. Two checks gate the kernel's lifecycle, `kernel-ready` and
`startup`: they are unhealthy until startup completes and once shutdown
begins, except on a node waiting in standby, which reports `Standby` instead.
`kernel-projections-registration` never takes a node out of rotation: it is
healthy, or degraded (200) while the kernel's own projections are still being
registered in the background. These checks report an operating condition:

| Check | Reports | Then |
| --- | --- | --- |
| `kernel-overload` | Degraded (200) while the node is over an `overload` limit and until it has stayed under them for the recovery period | Read the reason in the body. Do not take the node out of rotation; the other nodes are probably as busy |
| `storage-authorization` | Degraded (200) while a storage permission failure is recorded | The kernel log names the database, collection and refused operation. Fix the grant; the status clears when the kernel next reconciles the indexes on that collection successfully |
| `mongodb` | Degraded (200) with no writable server connected; unhealthy (503) with no server connected | Check the replica set and the network path to it |
| `single-writer-lease` | Unhealthy (503) once this kernel no longer holds the lease or cannot confirm its renewal in time; the kernel then shuts down. Registered only for `Localhost` clustering on persistent storage with the lease enabled | Find the other kernel on the same storage; see [Clustering](configuration.md#clustering) |

The probe status and traffic acceptance are separate. The kernel serves other
requests once startup has completed and until shutdown begins, whatever the
readiness status. Before that, and throughout standby, it refuses them with
HTTP 503 (`Retry-After: 1`) or gRPC `Unavailable`. So a started kernel can
answer 503 on readiness while it still serves requests, and a standby kernel
can answer 200 while it refuses them.
**Ready does not mean observers have caught up**; projections and reactors keep
catching up in the background.

Probes that cannot validate the certificate should use a dedicated listener:

| Setting | Default | Meaning |
| --- | --- | --- |
| `health.port` | unset | Extra HTTP/1.1 listener that serves the health paths |
| `health.tls` | `true` | TLS on that listener. `true` needs the `tls` certificate; set `false` for a private plaintext probe port |
| `health.exclusive` | `false` | Answer only the health paths on that listener, 404 for everything else |

Without `health.exclusive`, the Workbench, REST API and sign-in endpoints are
also reachable on the health port, so set it to `true` or keep the port
cluster-internal. gRPC is never served there. The production image contains no
shell or `curl`; probe from the orchestrator over HTTP, not with an exec
command.

On a single node with persistent storage, the kernel finishes startup only
after it holds the single-writer lease. A second kernel on the same storage
serves nothing and stays not ready. With lease standby on, it instead reports
`Standby` with 200 while it waits, unless another check is unhealthy, and
still serves nothing (see [Clustering](configuration.md#clustering)).

## Message size limits

| Setting | Default | Meaning |
| --- | --- | --- |
| `maxReceiveMessageSize` | 100 MiB | Largest gRPC message the kernel accepts |
| `maxSendMessageSize` | unset (no limit) | Largest gRPC message the kernel sends |

A `ResourceExhausted` error on a large append or query means a limit was hit.
Raise the kernel limit and the matching client limit together; the smaller of
the two wins. Prefer smaller batches over larger limits.

## Encryption certificate

`encryptionCertificate.certificatePath` and `certificatePassword` name the PFX
the kernel uses to protect its token signing keys and stored secrets. A
development image works without one; a production image requires it while the
kernel issues its own tokens. A configured path that does not exist stops
startup. Every node needs
the same certificate ring (the active certificate and its `previous` list); the
ring loads at startup and, unlike the TLS certificate, is never reloaded, so
any change to it needs a restart. Back every certificate up
with the data; losing one makes what it protected unreadable.

Overwriting the file at `certificatePath` with a new key pair is not a
rotation: nothing is left that can decrypt what the old key protected. A PFX
shared with TLS turns every TLS renewal into a rotation, so keep the old file
and list it under `previous`, or use a separate encryption certificate. Finish
any rolling upgrade before rotating: a webhook credential written by an
upgraded node carries a key id that older nodes cannot read. To rotate:

1. Issue the new file without overwriting the old one; back up both files and
   their passwords. Give it a later expiry than the old certificate: the
   kernel's own token authority issues tokens with the ring certificate that
   expires last, not the active one.
2. Make the new certificate active, list the old one under
   `encryptionCertificate.previous`, and restart every node with the identical
   ring.
3. Before retiring the old certificate, read
   `GET /diagnostics/encryption-certificates` (authenticated) on every node:
   `previousCertificatesInUse` must be `false` and
   `canRetirePreviousCertificates` `true`. The report covers only Data
   Protection keys. A webhook credential moves to the active certificate only
   when the credential itself is changed, so rewrite every webhook credential
   written before the rotation. Do not rely on logs instead: Chronicle warns
   once per previous certificate per process, naming only its key id, and
   only when it reads such a value, so no warning proves nothing. Also allow
   for tokens issued under the old certificate.
4. Remove the `previous` entry and restart every node. Keep the file in the
   backup set while any backup needs it.

Expiry alone is no reason to remove a previous certificate: it can still
decrypt.
