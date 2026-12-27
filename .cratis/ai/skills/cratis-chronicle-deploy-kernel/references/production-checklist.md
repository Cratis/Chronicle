<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/production-checklist.md -->
# Production go-live checklist

Work through every section before admitting traffic. Each item names where it
is taught.

**Image and configuration**

- The production image, pinned to a digest; no development image anywhere
  shared ([images](development-and-production.md)).
- Configuration in a read-only mounted `/app/chronicle.json`; every secret
  injected through the environment from a secret store.
- Identical configuration on every node.

**Storage** ([storage](storage.md))

- `storage.type` and `storage.connectionDetails` set explicitly; MongoDB is a
  replica set.
- Storage is empty or was only ever written by a production image.
- The database identity can create databases, or the platform provisions them
  and `createIfMissing` is `false`.
- Persistent volumes for file-based storage.

**Network and TLS** ([network and TLS](network-and-tls.md))

- A certificate valid for the service host name; clients trust its issuer.
- Only the kernel port is reachable by clients; silo, gateway and database
  ports are cluster-internal.
- Behind a proxy: HTTP/2 end to end, the proxy listed as trusted, no direct
  route to the kernel.
- An encryption certificate shared by all nodes and held in the backup set.

**Authentication** ([authentication](authentication.md))

- Authentication is on.
- The administrator was set up privately; the setup token is removed and logs
  that held it are restricted.
- One client application per service, each with its own secret.
- Administrator enforcement for operations is decided, and the audit warnings
  were reviewed first.

**Probes and shutdown**

- Startup and liveness on `/health/live`, readiness on `/health/ready`.
- A dedicated health port is exclusive or cluster-internal.
- The stop grace period exceeds `shutdown.drainTimeout` plus `shutdown.hostShutdownReserve` (13 s by default) plus any `preStop` sleep.

**Observers and jobs** ([configuration reference](configuration.md))

- Subscriber timeout, retry and quarantine settings match how the handlers
  behave under load.
- The definition-evolution policy is chosen deliberately, and someone owns
  pending recommendations when it is not `Automatic`.
- Job parallelism leaves headroom for live traffic.

**Outbound calls** ([webhook delivery](webhooks.md))

- Destination validation is set explicitly and allowed hosts are listed.

**Operations** ([upgrade and recovery](upgrade-and-recovery.md))

- A restore has been rehearsed in the documented order.
- The upgrade shape for the next release is known.
- Alerts on observer failures reach someone, and telemetry is exported
  (`cratis-observability` skill).
- A post-deploy gate checks that the application's observers are registered
  and running, not only that the kernel is ready.
