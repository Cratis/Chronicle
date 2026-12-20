---
name: cratis-chronicle-deploy-kernel
description: Use when an operator needs to run a Chronicle kernel, choose its image, configure it (storage, TLS, ports, authentication, observers, jobs, clustering, webhooks), probe its readiness, or upgrade, back up and restore it. Not for registering an application client (use cratis-chronicle-connect-application) or composing a local multi-service system (use cratis-multi-service-local-orchestration).
license: MIT
compatibility: Docker and access to the Chronicle container image; curl on the operator's machine for probes (the production image contains no shell or curl).
---
<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/SKILL.md -->

# Run, configure and operate a Chronicle kernel

## Contents

- Runtime
- Default: one development container
- Operational capabilities
- Alternatives to the default container
- Shared deployment
- Configuration catalog

## Runtime

The kernel is the Chronicle server: it stores events, runs observers (reactors, reducers, projections, webhooks) and serves the Workbench. Applications in every language connect to it over one TLS port. It ships as a container image. Container and network names below are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Aspire resource hosting is C#-only.

## Default: one development container

For a developer's machine, run the full development image. It bundles MongoDB, generates its own certificate and accepts local SDK clients without configuration.

```sh
docker run -d --name chronicle-dev -p 127.0.0.1:35000:35000 cratis/chronicle:latest-development
curl -kf https://localhost:35000/health/live
curl -kf https://localhost:35000/health/ready
```

- Everything is on port 35000: client connections, the Workbench at `https://localhost:35000/` (development sign-in `admin` / `ChangeMeNow!`) and health.
- A refused connection right after launch means the listener has not bound yet. Liveness answers 200 once it accepts requests; readiness can answer 503 during startup. Wait for readiness, then connect the application (`cratis-chronicle-connect-application` skill).
- `-k` is only for this loopback check of the generated certificate.
- Storage lives in the container. `docker rm -f chronicle-dev` discards it; never use that to reset a persistent store.
- Bind to loopback only. A development image has publicly known credentials and an unauthenticated database.

## Operational capabilities

Settings come from the file `/app/chronicle.json` and from `Cratis__Chronicle__…` environment variables, which override the file. Use the file for structure and the environment for secrets.

| Capability | What it gives; when to use it | Reference |
| --- | --- | --- |
| Images | `latest-development` (with MongoDB), `latest-development-slim` (bring a database), `latest` (production). The image, not an environment name, decides development behaviour | [Images](references/development-and-production.md) |
| Storage engines | `MongoDB`, `PostgreSql`, `MsSql`, `Sqlite`, `InMemory`; database naming and MongoDB grants; PostgreSQL pools | [Storage](references/storage.md) |
| Schema jobs | Run with `--migrate-only` or `--verify-schema` (or `storage.schemaAction`) to migrate or check the schema and exit, when serving nodes must not change it | [Storage](references/storage.md) |
| Platform-managed databases | `storage.connectionResolution` resolves server, database, schema and identity per store and namespace, when a platform places each tenant's database | [Storage](references/storage.md) |
| Compliance key store | Keep encryption keys for personal data in HashiCorp Vault or Azure Key Vault instead of the main storage | [Storage](references/storage.md) |
| Ports | One client port (35000), cluster-internal silo and gateway ports, optional health and federation ports | [Network and TLS](references/network-and-tls.md) |
| TLS | A PFX certificate on the kernel port; required in production | [Network and TLS](references/network-and-tls.md) |
| Behind a proxy | TLS off with cleartext HTTP/2 behind a terminating proxy; which proxies to trust | [Network and TLS](references/network-and-tls.md) |
| Health probes | `/health/live`, `/health/ready`, dedicated probe listener | [Network and TLS](references/network-and-tls.md) |
| Message size limits | Largest gRPC message accepted and sent | [Network and TLS](references/network-and-tls.md) |
| Encryption certificate | Protects signing keys and stored secrets; shared by all nodes, rotated with a previous list | [Network and TLS](references/network-and-tls.md) |
| Authentication | Built-in authority with users and client applications (default), external authority, or off for an embedded kernel | [Authentication](references/authentication.md) |
| Administrators | First-administrator setup, administrator-only operations, recovery, sign-in throttling | [Authentication](references/authentication.md) |
| Workbench sign-in through a proxy | `authentication.http.mode` `TrustedProxy` accepts the user an authenticating reverse proxy forwards | [Authentication](references/authentication.md) |
| Store access grants | Per-client and per-external-principal grants on event stores and namespaces, audited or enforced | [Authentication](references/authentication.md) |
| Feature flags | Turn kernel features such as the API or Workbench on or off | [Configuration](references/configuration.md) |
| Observer delivery and retry | Handler timeout, batch sizes, retries with backoff, quarantine thresholds, per-observer overrides | [Configuration](references/configuration.md) |
| Definition evolution | Whether a changed projection or reducer replays automatically or waits for an operator | [Configuration](references/configuration.md) |
| Jobs | Parallelism of replay and catch-up work | [Configuration](references/configuration.md) |
| Read models | Sink batch size and how many replayed versions to keep for reverting | [Configuration](references/configuration.md) |
| Named sinks and graphs | `sinks` stores read models in other MongoDB or SQL servers and graphs in Neo4j (`neo4j`), independent of event storage | [Configuration](references/configuration.md) |
| Memory budget | `memory` makes large reductions wait for room instead of exhausting the heap | [Configuration](references/configuration.md) |
| Back-pressure | `registration` queues client registrations and answers busy; `overload` reports a degraded node | [Configuration](references/configuration.md) |
| Occurrences, imports, patterns | Occurrence delivery retry, bulk-import limits, pattern capture per store | [Configuration](references/configuration.md) |
| Federation | Exchange public events between separate kernels on a dedicated port (35100); off by default | [Configuration](references/configuration.md) |
| Clustering | Single node (default) or a multi-node cluster through MongoDB or SQL membership; lease standby for platforms that start the replacement first; best-effort node roles | [Configuration](references/configuration.md) |
| Constraint index repair | Retries and time budgets for keeping constraint indexes in step with the log; startup ranges | [Configuration](references/configuration.md) |
| Shutdown | Drain time on stop | [Configuration](references/configuration.md) |
| Containers and Kubernetes | Memory and CPU sizing, StatefulSet shape with probes and disruption budget, crash dumps | [Container and Kubernetes](references/container-and-kubernetes.md) |
| Alerts | Incidents for observer failure conditions | [Configuration](references/configuration.md) |
| Webhooks and external services | Where the kernel may call out, delivery retry, quarantine probes, managed identity | [Webhooks](references/webhooks.md) |
| Upgrade, backup, restore | Single-node, rolling or stop-all upgrades, crossing major versions, restore order, System event store | [Upgrade](references/upgrade-and-recovery.md) |
| Troubleshooting | Symptom to setting | [Troubleshooting](references/troubleshooting.md) |

Kernel telemetry export is taught by the `cratis-observability` skill, and the Workbench by the `cratis-chronicle-web-workbench` skill.

## Alternatives to the default container

- **Development image without a database (`latest-development-slim`):** use when the database runs separately, for example to test against PostgreSQL. Set `storage.type` and `storage.connectionDetails`.
- **Compose or Aspire for a whole local system:** use when the kernel runs beside services and a front end. See the `cratis-multi-service-local-orchestration` skill.
- **Shared deployment with the production image:** below.

## Shared deployment

Use the production image for anything other people or systems reach. Resolve `cratis/chronicle:latest` to a digest and deploy that immutable reference (here `KERNEL_IMAGE`) so deployment and rollback are repeatable.

1. Provision persistent [storage](references/storage.md) first; for MongoDB a replica set, never a standalone server. Provision a TLS certificate valid for the service host name and an encryption certificate, both as PFX files.
2. Mount the certificates read-only at `/certs` and this configuration as `/app/chronicle.json`. Keep secrets out of the file; inject the connection string and both certificate passwords through the environment from a secret manager.

   ```json
   {
     "storage": { "type": "MongoDB" },
     "tls": { "certificatePath": "/certs/service.pfx" },
     "encryptionCertificate": { "certificatePath": "/certs/keys.pfx" }
   }
   ```

3. With the secret variables present in the operator's environment and an existing private network `backend`, start the kernel:

   ```sh
   docker run -d --name chronicle --network backend --stop-timeout 30 \
     -v "$PWD/chronicle.json:/app/chronicle.json:ro" -v "$PWD/certs:/certs:ro" \
     -e Cratis__Chronicle__Storage__ConnectionDetails \
     -e Cratis__Chronicle__Tls__CertificatePassword \
     -e Cratis__Chronicle__EncryptionCertificate__CertificatePassword \
     "$KERNEL_IMAGE"
   ```

   Route clients to port 35000 over trusted TLS with HTTP/2 support. Do not expose the database or the cluster ports to clients.
4. Set up [authentication](references/authentication.md) before opening access: create the administrator privately with the setup token (or preconfigure it from a secret), then one client application per service. Never publish logs containing the token.
5. Probe `/health/live` for liveness and `/health/ready` for readiness from inside the private network, using the host name on the certificate; do not disable certificate checks. If live but not ready, check storage connectivity and the startup log before restarting. If neither answers, check the listener, certificate mount paths and permissions. Readiness does not mean observers have caught up.
6. Walk the [production checklist](references/production-checklist.md), and rehearse the [restore order](references/upgrade-and-recovery.md) before the first upgrade. Keep the previous configuration and image digest; reverting an image does not undo storage writes.

## Configuration catalog

Every bindable setting, grouped by JSON object. Consult the [option index](references/kernel-options.md) for meanings and value sets before overriding one. Arrays use `[]`; named entries use `*`.

- `Root`: `port`, `bindTimeout`, `healthCheckEndpoint`, `maxReceiveMessageSize`, `maxSendMessageSize`, `strictEventTypeSchemaEventStores`.
- `health`: `port`, `tls`, `exclusive`.
- `events`: `queues`, `queueBoundedCapacity`, `queueBoundedEvents`, `statePersistenceInterval`, `constraintsVersionCheckInterval`, `causationPropertyRetention`, `queueDepletionWaitTimeoutMilliseconds`.
- `shutdown`: `drainTimeout`, `hostShutdownReserve`.
- `startup`: `busySiloWaitLimit`.
- `crashDumps`: `retain`.
- `features`: `api`, `workbench`, `changesetStorage`, `namespaceIncarnations`, `separateRecreatedNamespaceData`, `oAuthAuthority`, `projectionGenerations`, `isolatedPartitionReplay`, `skipUnchangedProjectionDefinitionWrites`.
- `storage`: `type`, `connectionDetails`, `connectionDetailsFile`, `databaseNamePrefix`, `systemDatabaseName`, `schema`, `createIfMissing`, `schemaMode`, `schemaAction`.
- `storage.postgreSqlEntra`: `enabled`, `managedIdentityClientId`.
- `storage.postgreSqlPooling`: `maxPoolSize`, `connectionIdleLifetimeSeconds`, `connectionPruningIntervalSeconds`.
- `storage.connectionResolution.connection`: `resolver`, `customType`.
- `storage.connectionResolution.connection.template`: `connectionString`, `database`, `schema`.
- `storage.connectionResolution.connection.http`: `endpoint`, `headers`, `timeout`.
- `storage.connectionResolution.connection.http.authentication`: `type`, `scope`, `tokenEndpoint`, `clientId`, `clientSecret`, `credential`, `refreshMargin`.
- `storage.connectionResolution.identity`: same options as its `connection` sibling, for credentials.
- `storage.connectionResolution`: `cacheDuration`.
- `sql`: `liveQueryPollIntervalSeconds`, `shadowIndexDdlTimeoutSeconds`.
- `neo4j`: `server`, `serverFile`, `userName`, `passwordSecret`, `passwordFile`, `databasePrefix`, `databaseMode`, `singleDatabase`, `createIfMissing`.
- `compliance.encryption.storage`: `type` (`vault` or `azure-key-vault`), `connectionDetails`.
- `compliance.encryption`: `revocationGrace`, `fenceTimeout`, `migrateFromDefaultStorage`, `legacyKeyHandling`.
- `compliance.encryption.legacyKeyScopes[]`: `eventStore`, `namespace`.
- `telemetry`: `metricNames`, `orleansTracing`, `eventSourceIdHashKey`, `grpcClientTracing`, `metricSeriesLimit`.
- `memory`: `enabled`, `budgetPercentOfAvailableMemory`, `budgetPercentUnderPressure`, `maximumWaitSeconds`, `minimumReservationBytes`, `reducerCostMultiplier`.
- `observers`: `maxConcurrentPartitions`, `maxConcurrentRegistrations`, `maxConcurrentSubscriptions`, `subscriberTimeout`, `liveDeliveryBudget`, `abandonedDeliveryHold`, `maxEventsPerSubscriberCall`, `maxEventsPerPage`, `maxBytesPerSubscriberCall`, `subscriptionReadyTimeout`, `maxRetryAttempts`, `backoffDelay`, `exponentialBackoffDelayFactor`, `maximumBackoffDelay`, `backoffScheduleSeconds`, `retryBudget`, `quarantineOnFailedPartitionCount`, `quarantineOnFailedPartitionPercentage`, `definitionEvolution`, `generationPromotion`, `deploymentConditionGracePeriod`, `pendingGenerationAlertAfter`, `replayOnDefinitionChange`, `watchdogInterval`, `stallWindow`, `idleDeactivationAfter`, `durableSubscriptions`, `dormantAfter`, `dormantKinds`, `dormantSafetyNet`, `dormantSafetyNetFullWake`, `maxConcurrentWakes`, `maxConcurrentCatchUpJobs`, `stuckBehindAfter`, `repairStuckProjectionSubscriptions`, `maxConcurrentLiveDeliveries`, `dormantResumeMaxEvents`, `durableSubscriptionCheckInterval`, `unseenRemovalEnabled`, `unseenRemovalAfter`, `unseenRemovalSweepInterval`, `unseenRemovalBatchSize`, `statePersistenceBatchInterval`, `writeCoalescingInterval`, `fanOutStrategy`, `maxCatchupRecoveryAttempts`.
- `observerRetryOverrides.*`: `maxRetryAttempts`, `backoffDelay`, `exponentialBackoffDelayFactor`, `maximumBackoffDelay`.
- `constraintIndexRepair`: `updateAttempts`, `attemptTimeout`, `postCommitBudget`, `timerTurnBudget`, `appendRepairBudget`, `appendRepairInterval`, `poisonThreshold`, `foldKeyLimit`, `catchUpExclusionLimit`, `catchUpSlots`.
- `occurrences`: `maxInFlight`, `maxAttempts`, `backoffDelay`, `exponentialBackoffDelayFactor`, `maximumBackoffDelay`.
- `imports`: `stagingRetention`, `retentionSweepInterval`, `commitChunkSize`, `maxChunkEvents`, `maxChunkBytes`.
- `alerts`: `enabled`, `incidentMetricsEnabled`, `excludeObservers`.
- `alerts.conditions.*`: `enabled`, `severity`, `raiseAfter`.
- `connectedClients`: `reviseIntervalSeconds`, `subscriptionCheckIntervalSeconds`, `subscriptionSettleSeconds`, `reservationTtlSeconds`, `staleThresholdSeconds`, `observeIntervalSeconds`, `keepAliveIntervalSeconds`, `graceSeconds`, `keeperMode`.
- `registration`: `acceptAsynchronously`, `maxConcurrentRegistrations`, `maxQueueAgeSeconds`, `busyRetryAfterSeconds`, `maxApplyAttempts`, `applyRetryDelaySeconds`.
- `overload`: `enabled`, `maxOldestPendingCallAgeSeconds`, `maxPendingCalls`, `maxRunningCalls`, `recoverySeconds`.
- `servers`: `observeIntervalSeconds`.
- `webhooks.probe`: `enabled`, `initialDelaySeconds`, `backoffFactor`, `maximumDelaySeconds`, `jitterRatio`, `timeoutSeconds`.
- `webhooks`: `validation`, `allowInsecureHttp`, `allowedHosts`, `eventStoreAllowedHosts`, `retryDelaySeconds`, `circuitBreakerSamplingDurationSeconds`, `circuitBreakerBreakDurationSeconds`, `requestTimeoutSeconds`, `testTimeoutSeconds`, `maximumRetryAfterSeconds`.
- `webhooks.managedIdentity`: `allowedScopes`, `allowedClientIds`, `allowSystemAssigned`.
- `webhooks.retry`: same options as `observers`, applied to webhook delivery.
- `externalServices`: `validation`, `allowInsecureHttp`, `allowedHosts`, `eventStoreAllowedHosts`.
- `clustering.roles`: `eventSequences`, `observers`.
- `clustering.singleWriterLease`: `enabled`, `ttl`, `acquireTimeout`, `standby`, `standbyStartupTimeout`.
- `clustering`: `type`, `siloPort`, `gatewayPort`, `gatewayEnabled`, `tlsEnabled`, `distributedGrainDirectoryEnabled`, `clusterId`, `serviceId`, `advertisedIP`, `defunctSiloCleanupPeriod`, `defunctSiloExpiration`, `probeTimeout`, `numMissedProbesLimit`, `numVotesForDeathDeclaration`, `tableRefreshTimeout`, `iAmAliveTablePublishTimeout`, `numProbedSilos`, `responseTimeout`.
- `jobs`: `maxParallelSteps`, `maxActiveStepsPerJob`, `deadJobThreshold`, `cleanupCadence`, `stepCheckpointBatchInterval`, `stepCheckpointFlushInterval`.
- `readModels`: `maxBatchSize`, `replayedVersionsToKeep`, `rollbackWindow`, `maxFollowingRetiredGenerations`, `guardSinkWritesOnWatermark`.
- `sinks`: `readModels`, `graphs`.
- `sinks.configurations.*`: `type`, `connectionDetails`, `connectionDetailsFile`, plus every `neo4j` option.
- `forwardedHeaders`: `knownProxies`, `knownNetworks`.
- `authentication.administratorRecovery`: `username`, `nonce`, `force`.
- `authentication`: `enabled`, `enforceAdministratorPolicyForOperations`, `enforceDestructiveOperations`, `enforceStoreEntitlements`, `authority`, `audience`, `requireHttpsMetadata`, `defaultAdminUsername`, `initialAdminSetupToken`, `defaultAdminPassword` (development image only).
- `authentication.eventStoreAccess[]`: `issuer`, `subject`, `isClient`, `eventStore`, `allEventStores`, `namespace`, `access`.
- `authentication.externalAdministratorClaim`: `type`, `value`.
- `authentication.adminUser`: `username`, `password`, `email`, `requirePasswordChangeOnFirstLogin`.
- `authentication.signInThrottling`: `maxFailedAttempts`, `maxFailedAttemptsPerUsername`, `windowSeconds`, `lockoutSeconds`, `maxTrackedEntries`.
- `authentication.http`: `mode`.
- `authentication.http.trustedProxy`: `knownProxies`, `knownNetworks`, `trustLoopback`, `userHeader`, `emailHeader`, `nameHeader`, `groupsHeader`, `administratorGroup`, `issuer`, `sharedSecret`, `sharedSecretHeader`, `signOutUrl`.
- `encryptionCertificate`: `certificatePath`, `certificatePassword`.
- `encryptionCertificate.previous[]`: `certificatePath`, `certificatePassword`.
- `patternDetection`: `enabled`, `overrides`, `facets`, `maximumCombinationSize`, `error`, `minimumSupport`, `minimumConfidence`, `decayFactor`, `persistenceInterval`.
- `workbench`: `basePath`.
- `tls`: `enabled`, `certificatePath`, `certificatePassword`.
- `federation`: `enabled`, `port`, `certificatePath`, `certificatePasswordPath`.
- `federation.certificates.*`: `path`, `passwordPath`.
- `federation.bindings.*`: `logicalSource`, `endpoint`, `serverPin`, `clientCertificate`, `remoteEventStore`, `remoteNamespace`, `targetEventStore`, `targetNamespace`.
- `federation.grants.*`: `clientPin`, `eventStore`, `namespaces`, `allPublic`, `eventTypes`.
- `federation.hosted`: `enabled`, `publicEndpoint`, `trustDomain`, `certificateLifetime`, `enrollmentLifetime`, `listenerCertificateLifetime`, `applications`, `requestsPerMinutePerSource`, `keyEncryptionKeyPath`, `previousKeyEncryptionKeyPath`, `maxConcurrentEnrollmentRequests`, `maxConcurrentRenewalRequests`.
- `federation.enrollment`: `codePath`, `allowedHosts`, `allowRestrictedAddresses`, `failureDuration`, `renewalCheckInterval`, `applications`.
- `federation.dial`: `enabled`, `eventStore`, `namespace`, `logicalSource`, `serve`, `serveEventTypes`.
- `federation.limits`: `maxBatchSize`, `maxEventsPerSecond`, `maxBytesPerSecond`, `maxBatchBytes`, `maxEventContentBytes`.
- `clients[].eventStores[]`: `eventStore`, `allEventStores`, `namespace`, `access`.
- `clients[]`: `clientId`, `clientSecret`.
