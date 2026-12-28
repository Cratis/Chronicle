---
title: Environment variables for Cratis Chronicle Server
description: Set any Chronicle Server option with environment variables using the Cratis__Chronicle__ prefix and double underscores for nested sections.
---
All configuration options can be set using environment variables with the prefix `Cratis__Chronicle__`. Use double underscores (`__`) to represent nested configuration sections.

## Example configuration

```json
{
  "port": 35000,
  "features": {
    "api": true,
    "workbench": true
  },
  "storage": {
    "type": "MongoDB",
    "connectionDetails": "mongodb://localhost:27017"
  }
}
```

## Variables

The table below covers the variables most deployments need. It is not the complete option surface — every
property on Chronicle's options types has an environment-variable form, built by joining the section names
with `__`. When a setting is missing here, find it on its own configuration page and translate the JSON path
the same way (`compliance.encryption.migrateFromDefaultStorage` becomes
`Cratis__Chronicle__Compliance__Encryption__MigrateFromDefaultStorage`).

| Variable | Description |
| --- | --- |
| Cratis__Chronicle__Port | The Chronicle port — HTTPS with HTTP/2 and HTTP/1.1 by default; HTTP/2-only h2c when TLS is disabled |
| Cratis__Chronicle__HealthCheckEndpoint | Health check endpoint path |
| Cratis__Chronicle__Telemetry__OrleansTracing | Export Orleans runtime and grain-call spans (default `false`); trace context propagation remains enabled; see [OpenTelemetry](open-telemetry.md#orleans-trace-volume) |
| Cratis__Chronicle__Telemetry__GrpcClientTracing | Enable kernel gRPC client tracing (default `false`); see [OpenTelemetry trace volume defaults](open-telemetry.md#trace-volume-defaults) |
| Cratis__Chronicle__Telemetry__MetricSeriesLimit | Most series each metric instrument holds (default `500`); see [how many series to expect](open-telemetry.md#how-many-series-to-expect) |
| Cratis__Chronicle__Telemetry__MongoDBCommandMetrics | Enable [MongoDB command and connection pool metrics](open-telemetry.md#mongodb-commands-and-connection-pools) (default `false`) |
| Cratis__Chronicle__Telemetry__MongoDBSlowCommandThreshold | Minimum duration or age for a [slow-command Warning](open-telemetry.md#slow-commands) (default `00:00:01`); requires `MongoDBCommandMetrics`; zero or below disables the Warnings |
| Cratis__Chronicle__Telemetry__MongoDBSlowCommandLogInterval | Completion Warning throttle window and in-flight report period (default `00:01:00`); values below one second use the default |
| Cratis__Chronicle__Health__Port | Dedicated HTTP/1.1 port for the health endpoint |
| Cratis__Chronicle__Health__Tls | Whether the dedicated health port uses TLS (default `true`) |
| Cratis__Chronicle__Federation__Enabled | Opens the dedicated federation listener and runs consumer bindings (default `false`); see [Federation](federation.md) |
| Cratis__Chronicle__Federation__Port | Port of the federation listener (default `35100`) |
| Cratis__Chronicle__Federation__CertificatePath | PKCS#12 certificate of the federation listener |
| Cratis__Chronicle__Federation__CertificatePasswordPath | File holding the federation certificate password |
| Cratis__Chronicle__Features__Api | Enable REST API endpoint |
| Cratis__Chronicle__Features__Workbench | Enable Workbench UI |
| Cratis__Chronicle__Features__ChangesetStorage | Enable changeset storage |
| Cratis__Chronicle__Features__OAuthAuthority | Enable internal OAuth authority |
| Cratis__Chronicle__Features__IsolatedPartitionReplay | Reserved: rebuild a replayed partition in isolation (default `false`, no effect yet) |
| Cratis__Chronicle__Features__SkipUnchangedProjectionDefinitionWrites | Skip re-persisting a projection definition that equals the stored one, including version and last-updated (default `false`); see [Feature toggles](features.md) |
| Cratis__Chronicle__Storage__Type | Storage provider type |
| Cratis__Chronicle__Storage__ConnectionDetails | Storage connection string |
| Cratis__Chronicle__Storage__ConnectionDetailsFile | Path of a file holding the storage connection string, such as a mounted Kubernetes Secret; set either this or `ConnectionDetails` |
| Cratis__Chronicle__Sinks__Configurations__\<name\>__ConnectionDetailsFile | Path of a file holding the connection string of a named sink; set either this or its `ConnectionDetails` |
| Cratis__Chronicle__Sinks__Configurations__\<name\>__ServerFile | Path of a file holding the bolt address of a named Neo4j sink; set either this or its `Server` |
| Cratis__Chronicle__Sinks__Configurations__\<name\>__PasswordFile | Path of a file holding the password of a named Neo4j sink; set either this or its `PasswordSecret` |
| Cratis__Chronicle__Neo4j__ServerFile | Path of a file holding the bolt address of the default graph connection; set either this or `Neo4j__Server` |
| Cratis__Chronicle__Neo4j__PasswordFile | Path of a file holding the password of the default graph connection; set either this or `Neo4j__PasswordSecret` |
| Cratis__Chronicle__Neo4j__MaxConnectionPoolSize | Most connections each Neo4j driver keeps open, kernel-wide (driver default 100); `-1` for unlimited, zero or other negative values stop startup |
| Cratis__Chronicle__Neo4j__ConnectionAcquisitionTimeout | How long to wait for a free Neo4j connection, kernel-wide, such as `00:00:30` (driver default one minute); must be greater than zero |
| Cratis__Chronicle__Storage__Schema | SQL schema for Chronicle's tables |
| Cratis__Chronicle__Storage__CreateIfMissing | Whether Chronicle creates missing databases and schemas |
| Cratis__Chronicle__Storage__PostgreSqlPooling__MaxPoolSize | Maximum PostgreSQL connections per database pool (default 20; connection string values take precedence) |
| Cratis__Chronicle__Storage__PostgreSqlPooling__ConnectionIdleLifetimeSeconds | PostgreSQL idle connection lifetime above the minimum pool size, in seconds (default 15) |
| Cratis__Chronicle__Storage__PostgreSqlPooling__ConnectionPruningIntervalSeconds | PostgreSQL idle pruning sample interval in seconds (default 5) |
| Cratis__Chronicle__Observers__SubscriberTimeout | Seconds an observer waits for its subscriber to answer (0 = indefinitely during catch-up and replay; live waits remain bounded by the Orleans response timeout) |
| `Cratis__Chronicle__ObserverSubscriberTimeouts__<key>` | Subscriber timeout for one exact, case-sensitive full observer key, in whole seconds from 1 to 3600 inclusive |
| Cratis__Chronicle__Observers__LiveDeliveryBudget | Maximum events delivered inline in a live call (default 100); larger batches are deferred to partition catch-up (0 or less disables the limit) |
| Cratis__Chronicle__Observers__MaxConcurrentPartitions | Upper bound on parallel job steps, applied together with `Jobs__MaxParallelSteps` (does not limit live event delivery) |
| Cratis__Chronicle__Observers__MaxConcurrentRegistrations | Maximum concurrent gRPC reactor and reducer registrations per silo (default 16; values below 1 disable the gate). Does not limit event append or observer delivery |
| Cratis__Chronicle__Observers__MaxConcurrentSubscriptions | Maximum concurrent projection subscriptions and failed-partition recovery batches per silo, shared by every event store (default 0, automatic: two per processor, at least 4 and at most 16) |
| Cratis__Chronicle__Observers__MaxRetryAttempts | Maximum retry attempts for observers |
| Cratis__Chronicle__Observers__BackoffDelay | Initial observer backoff delay in seconds |
| Cratis__Chronicle__Observers__ExponentialBackoffDelayFactor | Exponential backoff multiplier |
| Cratis__Chronicle__Observers__MaximumBackoffDelay | Maximum observer backoff delay in seconds |
| Cratis__Chronicle__Observers__DefinitionEvolution | Read-model evolution policy: `Automatic`, `PartialOnly`, or `Manual` |
| Cratis__Chronicle__ReadModels__MaxBatchSize | Maximum items per read-model batch (default 500; must be greater than zero): events per subscriber call when replaying a projection, and documents per fenced sink write. Projection replay splits event pages at this limit; see Read Models for fenced writes. |
| Cratis__Chronicle__ReadModels__MaxSnapshotsPerPage | Maximum snapshot limit and default page size for bounded snapshot requests (default 100; must be greater than zero). Calls without bounds are unaffected. |
| Cratis__Chronicle__ReadModels__ReplayedVersionsToKeep | Number of replay-generated read model versions to keep |
| Cratis__Chronicle__ReadModels__Futures__ParkingEnabled | Set aside projection futures that cannot be applied (default `false`). See [Parking projection futures](read-models.md#parking-projection-futures) |
| Cratis__Chronicle__ReadModels__Futures__ParkAge | Age at which a failed retry parks a projection future (default `1.00:00:00`) |
| Cratis__Chronicle__ReadModels__Futures__PendingCap | Maximum waiting futures per projection while parking is active (default 1000) |
| Cratis__Chronicle__ReadModels__Futures__ReprobeInterval | Interval before a projection future is reported again (default `00:00:30`) |
| Cratis__Chronicle__ReadModels__Futures__ReadmitBatchSize | Maximum projection futures parked or made to wait again at a time (default 100) |
| Cratis__Chronicle__Events__Queues | Number of event queues |
| Cratis__Chronicle__Webhooks__Validation | Webhook destination mode: `Warn`, `BlockLocalAddresses`, `BlockPrivateAddresses`, or `Enforce`; default `Warn` in Development builds, `BlockLocalAddresses` otherwise |
| Cratis__Chronicle__Webhooks__AllowInsecureHttp | Allow webhook HTTP in the Development runtime environment only (default `false`) |
| Cratis__Chronicle__Webhooks__AllowedHosts__0 | First globally approved webhook host; use successive indices for more |
| Cratis__Chronicle__Webhooks__EventStoreAllowedHosts__orders__0 | First approved webhook host for `orders`; replaces the global list |
| Cratis__Chronicle__ExternalServices__Validation | Independent HTTP capture destination mode, with the same modes and build-dependent defaults as Webhooks |
| Cratis__Chronicle__ExternalServices__AllowInsecureHttp | Allow capture HTTP in the Development runtime environment only (default `false`) |
| Cratis__Chronicle__ExternalServices__AllowedHosts__0 | First globally approved capture host |
| Cratis__Chronicle__ExternalServices__EventStoreAllowedHosts__orders__0 | First approved capture host for `orders`; replaces the global list |
| Cratis__Chronicle__Authentication__Enabled | Whether authentication is enforced (default `true`) - see [Authentication](authentication.md#turning-authentication-off) before turning it off |
| Cratis__Chronicle__Authentication__Authority | External OAuth authority URL |
| Cratis__Chronicle__Authentication__DefaultAdminUsername | Default admin username |
| Cratis__Chronicle__Authentication__InitialAdminSetupToken | Optional initial administrator setup token; supply through secret management and remove after setup |
| Cratis__Chronicle__Authentication__AdminUser__Username | Bootstrap admin username (falls back to the default admin username when empty) |
| Cratis__Chronicle__Authentication__AdminUser__Password | Bootstrap admin password, hashed on first startup |
| Cratis__Chronicle__Authentication__AdminUser__Email | Bootstrap admin email address |
| Cratis__Chronicle__Authentication__AdminUser__RequirePasswordChangeOnFirstLogin | Force a password change on the admin's first login |
| Cratis__Chronicle__Jobs__MaxParallelSteps | Maximum parallel job steps |
| Cratis__Chronicle__Clustering__Type | Clustering provider — `Localhost` (default), `MongoDB` (MongoDB storage), or `Sql` (SQL Server/PostgreSQL storage) |
| Cratis__Chronicle__Clustering__ClusterId | Orleans cluster id, identical on every node |
| Cratis__Chronicle__Clustering__ServiceId | Orleans service id, identical on every node |
| Cratis__Chronicle__Clustering__GatewayEnabled | Enable the Orleans client gateway (default `true`); set `false` when applications use only HTTP/gRPC |
| Cratis__Chronicle__Clustering__AdvertisedIP | In MongoDB/SQL clustering, advertise and bind the silo and enabled gateway to this local interface address |
| Cratis__Chronicle__Clustering__SiloPort | Orleans silo port (default 11111) |
| Cratis__Chronicle__Clustering__GatewayPort | Orleans gateway port (default 30000) |
| Cratis__Chronicle__Clustering__AdvertisedIP | IP address this node advertises to the cluster |
| Cratis__Chronicle__Clustering__DefunctSiloCleanupPeriod | Membership cleanup interval for MongoDB and Sql (default `01:00:00`; `00:00:00` disables) |
| Cratis__Chronicle__Clustering__DefunctSiloExpiration | Age at which defunct membership entries are removed (default `03:00:00`) |
| Cratis__Chronicle__Clustering__SingleWriterLease__Enabled | Single-writer protection for Localhost persistent storage (unset: automatic; `false`: opt out) |
| Cratis__Chronicle__Clustering__SingleWriterLease__Ttl | Lease lifetime, minimum `00:00:05` (default `00:00:30`) |
| Cratis__Chronicle__Clustering__SingleWriterLease__AcquireTimeout | Maximum startup wait; zero attempts once (default `00:02:00`) |
| Cratis__Chronicle__Clustering__SingleWriterLease__Standby | Report ready in standby while waiting for the lease, for start-before-stop rollouts (default `false`) |
| Cratis__Chronicle__Clustering__SingleWriterLease__StandbyStartupTimeout | How long standby may last after the lease is taken before readiness reports unhealthy (default `00:10:00`) |
| Cratis__Chronicle__Tls__Enabled | Use TLS on the Chronicle port (default `true`); `false` requires a private h2c backend behind an HTTPS proxy |
| Cratis__Chronicle__ForwardedHeaders__KnownProxies__0 | Trusted immediate proxy IP (index upward for more than one); see [Trusted reverse proxies](tls.md#trusted-reverse-proxies) |
| Cratis__Chronicle__ForwardedHeaders__KnownNetworks__0 | Trusted immediate proxy CIDR (index upward for more than one) |
| Cratis__Chronicle__Tls__CertificatePath | TLS certificate path (PFX) |
| Cratis__Chronicle__Tls__CertificatePassword | TLS certificate password |
| Cratis__Chronicle__EncryptionCertificate__CertificatePath | Encryption certificate path (PFX) — OAuth keys, webhook credentials, Data Protection keys |
| Cratis__Chronicle__EncryptionCertificate__CertificatePassword | Encryption certificate password |
| Cratis__Chronicle__EncryptionCertificate__Previous__0__CertificatePath | Path to a certificate that was active before, kept for decryption only during a [rotation](../encryption-certificate.md#rotating-the-certificate). Index upwards for more than one |
| Cratis__Chronicle__EncryptionCertificate__Previous__0__CertificatePassword | Password for that certificate |
| OTEL_EXPORTER_OTLP_ENDPOINT | OTLP receiver endpoint for telemetry export |
| OTEL_EXPORTER_OTLP_PROTOCOL | OTLP export protocol (`grpc` or `http/protobuf`) |
| OTEL_EXPORTER_OTLP_HEADERS | Additional headers for the OTLP exporter |
| OTEL_SERVICE_NAME | Service name reported to the telemetry backend |

## Port Configuration

```bash
# The single Chronicle port — gRPC (HTTP/2) plus HTTP/1.1 (default: 35000)
Cratis__Chronicle__Port=35000
```

## Health Check Endpoint

```bash
# Health check endpoint path (default: /health)
Cratis__Chronicle__HealthCheckEndpoint=/health
```

## Feature Toggles

```bash
# Enable or disable API (default: true)
Cratis__Chronicle__Features__Api=true

# Enable or disable Workbench (default: true)
Cratis__Chronicle__Features__Workbench=true

# Enable or disable Changeset Storage (default: false)
Cratis__Chronicle__Features__ChangesetStorage=false

# Enable or disable internal OAuth authority (default: true)
# Automatically disabled when external authority is configured
Cratis__Chronicle__Features__OAuthAuthority=true
```

## Storage

```bash
# Storage type (e.g., "MongoDB")
Cratis__Chronicle__Storage__Type=MongoDB

# MongoDB connection string
Cratis__Chronicle__Storage__ConnectionDetails=mongodb://localhost:27017

# SQL schema for Chronicle's tables (default: the database user's default schema)
Cratis__Chronicle__Storage__Schema=chronicle

# Create missing databases and schemas (default: true)
Cratis__Chronicle__Storage__CreateIfMissing=false

# Resolve connections per event store, namespace and purpose
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Resolver=Http
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Endpoint=https://platform-mgmt.example/internal/connections
```

### HTTP resolver authentication

Choose one of these alternatives alongside the HTTP resolver and endpoint above. Authentication to the resolver is independent of database authentication. Supply tokens and secrets from your deployment's secret store.

Static bearer token:

```bash
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Headers__Authorization='Bearer <token-from-your-secret-store>'
```

OAuth client credentials:

```bash
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__Type=ClientCredentials
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__TokenEndpoint=https://login.example/oauth2/token
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__ClientId=chronicle
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__ClientSecret='<from-your-secret-store>'
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__Scope=connections
```

Microsoft Entra ID with a user-assigned managed identity:

```bash
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__Type=AzureCredential
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__Credential=ManagedIdentity
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__ClientId='<resolver-identity-client-id>'
Cratis__Chronicle__Storage__ConnectionResolution__Connection__Http__Authentication__Scope=api://platform-mgmt/.default
```

`ManagedIdentity` is the default; omit `ClientId` for a system-assigned identity. For workload identity, set `Credential=WorkloadIdentity` and provide `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_FEDERATED_TOKEN_FILE` through your workload identity setup. Set the resolver's `ClientId` to the workload application's client id. `Credential=Default` selects the Azure SDK's default credential chain.

Do not combine an `Authorization` header with `Authentication__Type` other than `None`. Replace `Connection` with `Identity` in these paths when authenticating the identity slot's HTTP resolver instead.

See [storage connection resolution](storage-connection-resolution.md#authenticate-the-resolver) for JSON examples and every resolver setting.

## Observers

```bash
# Seconds an observer waits for its subscriber to answer a batch (0 = indefinitely, default: 30)
Cratis__Chronicle__Observers__SubscriberTimeout=30

# Override the subscriber timeout for one observer (env accepts the full key as a variable name)
env 'Cratis__Chronicle__ObserverSubscriberTimeouts__orders-webhook#my-store#Default#event-log=90' <kernel-command>

# Maximum retry attempts for failed partitions (0 = infinite, default: 10)
Cratis__Chronicle__Observers__MaxRetryAttempts=10

# Initial backoff delay in seconds (default: 1)
Cratis__Chronicle__Observers__BackoffDelay=1

# Exponential backoff factor (default: 2)
Cratis__Chronicle__Observers__ExponentialBackoffDelayFactor=2

# Maximum backoff delay in seconds (default: 600)
Cratis__Chronicle__Observers__MaximumBackoffDelay=600
```

## Events

```bash
# Number of appended event queues to use (default: 2)
Cratis__Chronicle__Events__Queues=2
```

## Constraint index repair

```bash
# Total in-turn attempts to write a constraint index update (1 to 10, default: 3)
Cratis__Chronicle__ConstraintIndexRepair__UpdateAttempts=3

# Time budget for a repair performed in the turn of an append (default: 00:00:05)
Cratis__Chronicle__ConstraintIndexRepair__AppendRepairBudget=00:00:05

# Consecutive identical failures before a failure is settled as poison (default: 5)
Cratis__Chronicle__ConstraintIndexRepair__PoisonThreshold=5
```

See [Constraint index repair](constraint-index-repair.md) for every setting.

## Read models

```bash
# Number of replay-generated read model versions to keep per read model (default: 1)
Cratis__Chronicle__ReadModels__ReplayedVersionsToKeep=1
```

## Authentication

```bash
# External OAuth authority URL (optional)
# When not set, uses internal OpenIdDict-based authority
Cratis__Chronicle__Authentication__Authority=https://your-oauth-provider.com

# Default admin username (default: "admin")
Cratis__Chronicle__Authentication__DefaultAdminUsername=admin

# Bootstrap the initial admin user on first startup. The password is hashed
# immediately on use and never retained. Supply it from your secret store.
Cratis__Chronicle__Authentication__AdminUser__Username=admin
Cratis__Chronicle__Authentication__AdminUser__Password=your-secure-password
Cratis__Chronicle__Authentication__AdminUser__RequirePasswordChangeOnFirstLogin=true
```

When `AdminUser__Password` is left empty, the admin user is created without a password and goes through the
initial password setup flow in the Workbench. See [Authentication](authentication.md) for the full flow.

## Encryption certificate

```bash
# Required in production - the internal OAuth authority refuses to start without it
Cratis__Chronicle__EncryptionCertificate__CertificatePath=/certs/encryption-cert.pfx
Cratis__Chronicle__EncryptionCertificate__CertificatePassword=your-certificate-password
```

See [Data Protection Key Encryption](../encryption-certificate.md) for generating and mounting the certificate.

## Clustering

```bash
# Clustering provider - explicitly use MongoDB for MongoDB storage, Sql for SQL Server/PostgreSQL
Cratis__Chronicle__Clustering__Type=MongoDB

# Identical on every node so they join the same cluster
Cratis__Chronicle__Clustering__ClusterId=chronicle
Cratis__Chronicle__Clustering__ServiceId=chronicle
```

See [Clustering](clustering.md) for the full set of clustering properties. All nodes must share one cluster database and cluster identity. SQL clustering is opt-in and does not support SQLite; the default remains `Localhost` for every storage type.

## Open Telemetry

```bash
# OTLP receiver endpoint (e.g. local Aspire Dashboard or OpenTelemetry Collector)
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317

# Export protocol: grpc (default) or http/protobuf
OTEL_EXPORTER_OTLP_PROTOCOL=grpc

# Additional headers, e.g. API keys for cloud backends
OTEL_EXPORTER_OTLP_HEADERS=x-api-key=your-api-key

# Override the service name reported to the telemetry backend
OTEL_SERVICE_NAME=Chronicle
```

See the [Open Telemetry](open-telemetry.md) configuration page for full details.
