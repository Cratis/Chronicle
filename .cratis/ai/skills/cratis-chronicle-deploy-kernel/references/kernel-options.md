<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/kernel-options.md -->
# Kernel option index

## Contents

- Root
- health
- events
- shutdown
- startup
- crashDumps
- features
- storage
- storage.postgreSqlEntra
- storage.postgreSqlPooling
- storage.connectionResolution.connection
- storage.connectionResolution.connection.template
- storage.connectionResolution.connection.http
- storage.connectionResolution.connection.http.authentication
- storage.connectionResolution
- sql
- neo4j
- compliance.encryption
- compliance.encryption.legacyKeyScopes[]
- telemetry
- memory
- observers
- observerRetryOverrides.*
- constraintIndexRepair
- occurrences
- imports
- alerts
- alerts.conditions.*
- connectedClients
- registration
- overload
- servers
- webhooks.probe
- webhooks
- webhooks.managedIdentity
- webhooks.retry
- externalServices
- clustering.roles
- clustering.singleWriterLease
- clustering
- jobs
- readModels
- sinks
- sinks.configurations.*
- forwardedHeaders
- authentication.administratorRecovery
- authentication
- authentication.eventStoreAccess[]
- authentication.externalAdministratorClaim
- authentication.externalApplicationClaim
- authentication.adminUser
- authentication.signInThrottling
- authentication.http
- authentication.http.trustedProxy
- encryptionCertificate
- encryptionCertificate.previous[]
- patternDetection
- workbench
- tls
- federation
- federation.certificates.*
- federation.bindings.*
- federation.grants.*
- federation.hosted
- federation.enrollment
- federation.dial
- federation.limits
- clients[].eventStores[]
- clients[]
- storage.connectionResolution.identity
- compliance.encryption.storage

Paths are relative to the root of `chronicle.json`. `[]` denotes each array element; `*` denotes a configured map key. For environment variables prefix `Cratis__Chronicle__`, replace dots with double underscores and use numeric array indices.

## Root

- `port` — Port to listen on for all Chronicle traffic — gRPC and the Workbench, API and OAuth flows.
- `bindTimeout` — The maximum time to retry any bind failure with EADDRINUSE.
- `healthCheckEndpoint` — The health check endpoint.
- `maxReceiveMessageSize` — The maximum size, in bytes, of a gRPC message the kernel accepts from a client.
- `maxSendMessageSize` — The maximum size, in bytes, of a gRPC message the kernel sends to a client.
- `strictEventTypeSchemaEventStores` — The event stores that retain strict event type schema validation instead of allowing additive evolution.

## health

- `port` — The optional dedicated port for the health endpoint.
- `tls` — Whether the dedicated health Port uses TLS.
- `exclusive` — Whether the dedicated health Port serves the health endpoint exclusively.

## events

- `queues` — Number of appended event queues to use.
- `queueBoundedCapacity` — Bounded capacity of each appended-events queue channel.
- `queueBoundedEvents` — The most events an observer may have waiting in an appended-events queue before it is spilled to catch-up.
- `statePersistenceInterval` — Number of appends after which an event sequence persists its state as a warm-start snapshot.
- `constraintsVersionCheckInterval` — How often an active event sequence checks whether the event store's constraints have changed.
- `causationPropertyRetention` — Controls whether causation property values are retained in newly persisted events: `Retain` or `Omit`.
- `queueDepletionWaitTimeoutMilliseconds` — Timeout in milliseconds for the final wait on the appended-events queue to become empty when awaiting depletion.

## shutdown

- `drainTimeout` — The shared drain budget, capped at the host shutdown timeout minus the host shutdown reserve.
- `hostShutdownReserve` — The time reserved after the observer drain for Orleans silo stop, reminders, and hosted services.

## startup

- `busySiloWaitLimit` — How long a required startup step keeps waiting for a silo that is up but not answering before the server treats it as a real failure and stops.

## crashDumps

- `retain` — How many crash dump files to keep. At each start the kernel tries to delete the oldest matching dumps beyond that number; `0` (default) deletes nothing. Best effort, not a guaranteed bound: see [Crash dumps](container-and-kubernetes.md#crash-dumps).

## features

- `api` — Whether the API is enabled.
- `workbench` — Whether the Workbench is enabled.
- `changesetStorage` — Whether the Changeset Storage is enabled.
- `namespaceIncarnations` — Whether namespace incarnation issuance and lifecycle coordination are enabled (default false). Enable only after every silo and administration endpoint is upgraded.
- `separateRecreatedNamespaceData` — Whether a recreated namespace gets a separate physical data location (default false; needs `namespaceIncarnations`). Never turn it off once recreated namespaces exist: their data would look empty.
- `oAuthAuthority` — Whether the OAuth Authority is enabled.
- `projectionGenerations` — Whether rebuilding a projection builds its next materialization generation alongside the active one.
- `isolatedPartitionReplay` — Whether replaying a single partition of an eligible projection rebuilds it in isolation, out of sight of the live read model.
- `skipUnchangedProjectionDefinitionWrites` — Whether registering a projection definition equal to the stored one skips replacing it (default false).

## storage

- `type` — The type of storage used: `MongoDB`, `PostgreSql`, `MsSql`, `Sqlite` or `InMemory` (case-insensitive).
- `connectionDetails` — The connection details for the storage.
- `connectionDetailsFile` — The path of a file holding the ConnectionDetails, for instance a mounted Kubernetes Secret.
- `databaseNamePrefix` — The prefix prepended to every MongoDB database name.
- `systemDatabaseName` — The name the System event store's MongoDB databases are named by, in place of the event store name.
- `schema` — The SQL schema Chronicle keeps its tables in.
- `createIfMissing` — Whether Chronicle creates databases and schemas that do not exist.
- `schemaMode` — The runtime policy for versioned SQL schemas: `Migrate` or `Verify`.
- `schemaAction` — The one-shot schema action: `None`, `MigrateAndExit` or `VerifyAndExit`.

## storage.postgreSqlEntra

- `enabled` — Whether PostgreSQL passwords are obtained from Microsoft Entra.
- `managedIdentityClientId` — The optional client id of a user-assigned managed identity for DefaultAzureCredential.

## storage.postgreSqlPooling

- `maxPoolSize` — The maximum number of connections per database pool.
- `connectionIdleLifetimeSeconds` — How many seconds a connection can remain idle before being closed when the pool exceeds its minimum size.
- `connectionPruningIntervalSeconds` — How often, in seconds, the pool samples idle connections for pruning.

## storage.connectionResolution.connection

- `resolver` — The resolver to use: `Default`, `Template`, `Http` or `Custom`.
- `customType` — The IConnectionResolver type used when Resolver is ConnectionResolverType.Custom.

## storage.connectionResolution.connection.template

- `connectionString` — The connection string template.
- `database` — The database name template.
- `schema` — The schema name template.

## storage.connectionResolution.connection.http

- `endpoint` — The endpoint the request is posted to.
- `headers` — Headers sent with every request, for instance an API key.
- `timeout` — How long to wait for the endpoint to answer.

## storage.connectionResolution.connection.http.authentication

- `type` — How the kernel authenticates to the resolver endpoint: `None`, `ClientCredentials` or `AzureCredential`.
- `scope` — The scope the token is requested for, for instance api://<app-id>/.default.
- `tokenEndpoint` — The OAuth 2.0 token endpoint, used with HttpConnectionResolverAuthenticationType.ClientCredentials.
- `clientId` — The client id.
- `clientSecret` — The client secret, used with HttpConnectionResolverAuthenticationType.ClientCredentials.
- `credential` — The Azure credential used with `AzureCredential`: `ManagedIdentity`, `WorkloadIdentity` or `Default`.
- `refreshMargin` — How long before it expires a token is renewed.

## storage.connectionResolution

- `cacheDuration` — How long a resolved connection is kept in memory when the resolver does not say when it expires.

## sql

- `liveQueryPollIntervalSeconds` — The interval in seconds between polls of the database for live, database-watching queries.
- `shadowIndexDdlTimeoutSeconds` — The finite timeout in seconds for shadow-index CREATE and DROP statements and their reconciliation deadline.

## neo4j

- `server` — The server URI, for instance bolt://localhost:7687 or neo4j+s://graph.example.
- `serverFile` — The path of a file holding the Server, for instance a mounted Kubernetes Secret.
- `userName` — The optional user name to authenticate with.
- `passwordSecret` — The name of the configuration key holding the password, for instance Neo4j:Password or an environment variable name such as NEO4J_PASSWORD.
- `passwordFile` — The path of a file holding the password, for instance a mounted Kubernetes Secret.
- `databasePrefix` — The optional prefix of the database names, for sharing one Neo4j server between applications.
- `databaseMode` — How the graphs of the event stores and namespaces are placed: `PerNamespace` or `Single`.
- `singleDatabase` — The name of the database used in Neo4jDatabaseMode.Single mode.
- `createIfMissing` — Whether a missing database is created on first use.

## compliance.encryption

- `revocationGrace` — The grace allowed for a release already holding key material before erasure confirmation.
- `fenceTimeout` — The longest a single encryption key fence read or write may wait for the key store.
- `migrateFromDefaultStorage` — Whether the default storage backend keeps serving encryption keys alongside Storage while keys are migrated into it.
- `legacyKeyHandling` — What the server does at startup when encryption keys stored under earlier names still need the key upgrade: `Warn` or `Refuse`.

## compliance.encryption.legacyKeyScopes[]

- `eventStore` — The exact name of the event store.
- `namespace` — The exact name of the namespace.

## telemetry

- `metricNames` — The metric naming mode.
- `orleansTracing` — Whether Orleans runtime and grain-call spans are exported.
- `eventSourceIdHashKey` — The deployment key used to hash event source ids.
- `grpcClientTracing` — Whether gRPC client tracing is enabled.
- `metricSeriesLimit` — The most series each metric instrument holds.

## memory

- `enabled` — Whether work with a large footprint waits for room in the memory budget before it runs.
- `budgetPercentOfAvailableMemory` — The share of the memory available to the process, from 1 to 100, that is budgeted for work with a large footprint.
- `budgetPercentUnderPressure` — The share of the budget, from 1 to 100, that remains while the garbage collector reports a high memory load.
- `maximumWaitSeconds` — The time in seconds a reservation waits for room before it is let through regardless.
- `minimumReservationBytes` — The estimated size in bytes below which work does not reserve memory at all.
- `reducerCostMultiplier` — How many times the size of a reducer state its reduce is expected to hold at its peak.

## observers

- `maxConcurrentPartitions` — The upper bound on how many job steps run in parallel.
- `maxConcurrentRegistrations` — The maximum number of gRPC reactor and reducer registrations running concurrently on a silo.
- `maxConcurrentSubscriptions` — The maximum number of projection subscriptions and failed-partition recoveries running concurrently on a silo.
- `subscriberTimeout` — How many seconds an observer waits for its subscriber to answer before giving up on the batch.
- `liveDeliveryBudget` — The maximum number of events delivered inline in one live observer call.
- `abandonedDeliveryHold` — The maximum time in seconds to hold an abandoned client delivery after its timeout.
- `maxEventsPerSubscriberCall` — The most events handed to a client-owned or webhook subscriber in one call during catch-up, replay and partition recovery.
- `maxEventsPerPage` — The most events in one page handed to a client reactor or reducer that declared page delivery, on every path.
- `maxBytesPerSubscriberCall` — The most bytes of event content, and for a reducer of the states it reduces from, handed to a client reactor or reducer that declared page delivery, in one call, on every path.
- `subscriptionReadyTimeout` — The timeout in seconds to wait for an event store subscription to become ready before returning to the client.
- `maxRetryAttempts` — The maximum number of retries that can be attempted on a failed observer partition. Default `10`; `0` turns off this attempt limit only: the observer quarantine thresholds below still apply. These settings govern reactors, reducers and projections; webhooks read `webhooks.retry` instead, which has its own defaults. The limit counts per retry budget: a retry that fails at a later event than the previous one, or clearing the partition's quarantine, starts a new budget, so only a partition that keeps failing at the same event uses it up and is quarantined.
- `backoffDelay` — The delay for attempting to retry a failed partition in seconds.
- `exponentialBackoffDelayFactor` — The retry delay exponential factor.
- `maximumBackoffDelay` — The max delay time in seconds for retrying a failed partition.
- `backoffScheduleSeconds` — The webhook retry delays in seconds. Used by webhooks only, from `webhooks.retry`.
- `retryBudget` — The webhook retry budget from the first attempt since quarantine was cleared. Used by webhooks only, from `webhooks.retry`.
- `quarantineOnFailedPartitionCount` — The threshold for quarantining an observer based on the number of failed partitions. Default `0`: never quarantine the observer on this count. A partition whose last attempt timed out is not counted.
- `quarantineOnFailedPartitionPercentage` — The threshold for quarantining an observer based on the share of failed partitions, written as a fraction (`0.5` is half). Default `0`: never quarantine the observer on this share. The share is not of every partition the observer has processed: failed partitions are counted as for `quarantineOnFailedPartitionCount`, and divided by the distinct partitions that are failing now or are among the last 100 that failed and recovered.
- `definitionEvolution` — The policy for evolving read models when a projection or reducer definition changes: `Automatic`, `PartialOnly` or `Manual`.
- `generationPromotion` — The promotion gate for projection generations.
- `deploymentConditionGracePeriod` — How long the deployment condition must hold before promotion.
- `pendingGenerationAlertAfter` — How long a generation may remain pending before an alert is raised.
- `replayOnDefinitionChange` — Whether reactors and webhooks should automatically replay when their definition changes. Default `false`: a changed reactor or webhook does not replay; the development images set `true`. Projection and reducer changes follow `definitionEvolution` instead.
- `watchdogInterval` — The interval in seconds between watchdog checks on each observer.
- `stallWindow` — How long an observer's position must stay put while events it observes are waiting, and the end of the event sequence keeps advancing, before its measured progress is reported as stalled.
- `idleDeactivationAfter` — How many seconds an observer that has no subscription and no pending work stays resident before it is released.
- `durableSubscriptions` — Whether, and how, an observer records its subscription in its state document: `Off`, `Shadow` or `Release`.
- `dormantAfter` — How many seconds a subscribed observer that has nothing to do stays resident before it is released.
- `dormantKinds` — The kinds of subscription whose observer is released when dormant and woken from its durable record.
- `dormantSafetyNet` — How many seconds pass at most before the safety net of an appended events queue looks for observers it holds no live subscription for that have an event waiting.
- `dormantSafetyNetFullWake` — The most seconds between two wake-ups of an observer that stays without a live subscription after it was woken.
- `maxConcurrentWakes` — How many dormant observers one silo wakes at the same time.
- `maxConcurrentCatchUpJobs` — How many catch-up jobs run at the same time in one event store namespace.
- `dormantResumeMaxEvents` — How many events a woken observer may read and deliver from its cursor before the wake falls back to a catch-up job.
- `durableSubscriptionCheckInterval` — How often each appended events queue compared its live subscriptions with the stored durable ones.
- `unseenRemovalEnabled` — Whether the kernel removes client reactors and reducers that no client has subscribed to for UnseenRemovalAfter.
- `unseenRemovalAfter` — How long a client reactor or reducer can go without any client holding a subscription to it, in every namespace, before the kernel removes it and its records, when UnseenRemovalEnabled is on.
- `unseenRemovalSweepInterval` — How often each silo looks for client observers that have not been seen for UnseenRemovalAfter, when UnseenRemovalEnabled is on.
- `unseenRemovalBatchSize` — How many observers one storage read of the unseen-observer sweep covers.
- `statePersistenceBatchInterval` — The number of consecutive progress-only batches after which the observer's NextEventSequenceNumber is made durable.
- `writeCoalescingInterval` — The maximum time in seconds the observer holds back reported handled-event counts and the follow-up writes of partition failures before making them durable.
- `fanOutStrategy` — The strategy used to fan events out when multiple instances of the same client are connected.
- `maxCatchupRecoveryAttempts` — The maximum number of consecutive times the watchdog will recover an observer stuck "preparing catch-up" with no catch-up job driving it forward before giving up and quarantining the observer instead.
- `stuckBehindAfter` — How long a cursor may stay unchanged with events waiting before the queue logs `ObserverStuckBehind` and counts `cratis.chronicle.observer.stuck_behind` (default 30 minutes; zero or less disables both and the repair).
- `repairStuckProjectionSubscriptions` — Whether a stuck projection with no live subscription triggers a reconciliation request, at most one per namespace per `stuckBehindAfter` (default false).
- `maxConcurrentLiveDeliveries` — How many live observer deliveries a silo dispatches at once; a delivery that finds no place moves its observer to catch-up (default 0, no limit; server-level).

## observerRetryOverrides.*

Each entry is keyed by the full observer key `<observer id>#<event store>#<namespace>#<event sequence id>`; a bare observer id never matches.

- `maxRetryAttempts` — The maximum number of retry attempts for a failed partition, where zero means unlimited. Cannot be negative.
- `backoffDelay` — The base backoff delay in seconds. Must be greater than 0.
- `exponentialBackoffDelayFactor` — The factor the backoff delay grows with for every attempt. Must be finite and at least 1.
- `maximumBackoffDelay` — The maximum backoff delay in seconds. Must be greater than 0.

## constraintIndexRepair

- `updateAttempts` — The total number of in-turn attempts, the first try included, to write a constraint index update.
- `attemptTimeout` — How long Chronicle waits for a single index write before it cancels the attempt and abandons the wait; storage may still complete the write.
- `postCommitBudget` — The time budget for updating the constraint indexes after an append has committed.
- `timerTurnBudget` — The time budget for one timer-driven repair or catch-up turn.
- `appendRepairBudget` — The time budget for a repair performed in the turn of an append.
- `appendRepairInterval` — The minimum time between repairs started by appends.
- `poisonThreshold` — The number of times the same failure at the same position must repeat before it is settled as poison.
- `foldKeyLimit` — The maximum number of staged keys and differences a single fold may retain.
- `catchUpExclusionLimit` — The maximum number of excluded hashes a catch-up retains before its boundary is raised.
- `catchUpSlots` — The number of catch-ups that may run concurrently in a silo.

## occurrences

- `maxInFlight` — The maximum simultaneous live leases per trigger.
- `maxAttempts` — The attempt limit before quarantine; zero permits unlimited attempts.
- `backoffDelay` — The initial retry delay in seconds.
- `exponentialBackoffDelayFactor` — The exponential retry factor.
- `maximumBackoffDelay` — The maximum retry delay in seconds.

## imports

- `stagingRetention` — How long an import may stay open without activity before it is abandoned and its staging discarded.
- `retentionSweepInterval` — How often the kernel looks for imports that have outlived StagingRetention.
- `commitChunkSize` — How many staged events the commit appends in one call to the event sequence.
- `maxChunkEvents` — The most events one staged chunk may carry.
- `maxChunkBytes` — The most bytes one staged chunk may carry, counting the content of its events and their tags, named tags, causation and idempotency keys.

## alerts

- `enabled` — Whether alerts are raised at all.
- `incidentMetricsEnabled` — Whether open incident gauges are produced and incident storage is sampled for metrics.
- `excludeObservers` — The observer identifiers to leave out of alerting, for known-noisy or development observers.

## alerts.conditions.*

- `enabled` — Whether the condition raises alerts.
- `severity` — The severity to raise the condition with, or null to keep the built-in default of the condition.
- `raiseAfter` — How long a partition has to keep failing, while still being retried, before partition-failing raises.

## connectedClients

- `reviseIntervalSeconds` — The interval in seconds between revisions of the connected clients state.
- `subscriptionCheckIntervalSeconds` — The longest interval in seconds between checks of a connected client's subscription that is known to be intact.
- `subscriptionSettleSeconds` — The number of seconds after a silo starts shutting down, and again after it is declared dead, during which every connected client's subscription on the remaining silos is checked every ReviseIntervalSeconds.
- `reservationTtlSeconds` — The number of seconds a connection reservation is kept before it expires.
- `staleThresholdSeconds` — The number of seconds a client can go unseen before it is considered disconnected.
- `observeIntervalSeconds` — The interval in seconds between observations of the connected clients for observers.
- `keepAliveIntervalSeconds` — The interval in seconds between keep-alive messages sent to a connected client.
- `graceSeconds` — How long in seconds a connect or a keep-alive waits for the kernel's own bookkeeping, which is done by grains, before it answers anyway.
- `keeperMode` — How the open stream of a client keeps its subscriptions in place: `Legacy` or `SiloLocal`.

## registration

- `acceptAsynchronously` — Whether the kernel accepts registrations durably and applies them in the background instead of applying them before it answers.
- `claimBasedRetirement` — Whether a client's full registration also retires projections the same registrant registered before a kernel restart but now omits. Off by default. Enable it only when no older kernel is running and the data stores hold no registrant records from an earlier version; restarting the kernel does not remove those records.
- `maxConcurrentRegistrations` — How many distinct registrations one registering grain applies at the same time.
- `maxQueueAgeSeconds` — How long a registration may wait in the queue, in seconds, before it is answered with a retryable "busy" response instead of waiting for the caller's call timeout.
- `busyRetryAfterSeconds` — The number of seconds a busy response tells the caller to wait before it retries.
- `maxApplyAttempts` — How many times an accepted registration is applied before it is recorded as failed.
- `applyRetryDelaySeconds` — The number of seconds to wait between attempts to apply an accepted registration.

## overload

- `enabled` — Whether overload is evaluated at all.
- `maxOldestPendingCallAgeSeconds` — How long, in seconds, a grain call may have been waiting for its answer before the silo reports itself as overloaded.
- `maxPendingCalls` — How many calls to one grain type may be waiting for their answer, from this silo, before the silo reports itself as overloaded.
- `maxRunningCalls` — How many calls to grains of one type may be running on this silo at once, interleaved or not, before the silo reports itself as overloaded.
- `recoverySeconds` — How long, in seconds, the silo has to stay under every limit before it stops reporting itself as recovering.

## servers

- `observeIntervalSeconds` — The interval in seconds between observations of server instances for the live Workbench view.

## webhooks.probe

- `enabled` — Whether automatic probing is enabled.
- `initialDelaySeconds` — The initial probe delay in seconds.
- `backoffFactor` — The exponential backoff multiplier.
- `maximumDelaySeconds` — The maximum sampled probe backoff in seconds.
- `jitterRatio` — The symmetric jitter ratio, in the interval [0, 1).
- `timeoutSeconds` — The delivery deadline in seconds.

## webhooks

- `validation` — The destination validation mode: `Warn`, `Enforce`, `BlockLocalAddresses` or `BlockPrivateAddresses`.
- `allowInsecureHttp` — Whether HTTP is allowed in Development.
- `allowedHosts` — The global host allow-list, with exact hosts or wildcard subdomains such as *.example.com.
- `eventStoreAllowedHosts` — Host allow-lists keyed by event-store name.
- `retryDelaySeconds` — The delay in seconds used as the base for the exponential backoff between webhook delivery retries.
- `circuitBreakerSamplingDurationSeconds` — The duration in seconds over which failures are sampled by the webhook delivery circuit breaker.
- `circuitBreakerBreakDurationSeconds` — The duration in seconds the webhook delivery circuit breaker stays open after it trips.
- `requestTimeoutSeconds` — The timeout in seconds applied to each individual webhook delivery request.
- `testTimeoutSeconds` — The timeout in seconds applied when testing a webhook endpoint.
- `maximumRetryAfterSeconds` — The maximum accepted Retry-After delay in seconds.

## webhooks.managedIdentity

- `allowedScopes` — The allowed scopes, matched exactly ignoring case.
- `allowedClientIds` — The allowed non-empty client ids, matched exactly.
- `allowSystemAssigned` — Whether an empty client id may use the system-assigned identity or the workload identity environment default.

## webhooks.retry

The retry, parking and quarantine policy for webhooks. It has the same settings as `observers` but is read independently of it, with its own defaults: `maxRetryAttempts` `0` (no attempt limit; `retryBudget` bounds the retries instead), `quarantineOnFailedPartitionCount` `5` and `quarantineOnFailedPartitionPercentage` `0.5`. For a webhook, only quarantined partitions count towards those two thresholds.

- `maxConcurrentPartitions` — The upper bound on how many job steps run in parallel.
- `maxConcurrentRegistrations` — The maximum number of gRPC reactor and reducer registrations running concurrently on a silo.
- `maxConcurrentSubscriptions` — The maximum number of projection subscriptions and failed-partition recoveries running concurrently on a silo.
- `subscriberTimeout` — How many seconds an observer waits for its subscriber to answer before giving up on the batch.
- `liveDeliveryBudget` — The maximum number of events delivered inline in one live observer call.
- `abandonedDeliveryHold` — The maximum time in seconds to hold an abandoned client delivery after its timeout.
- `maxEventsPerSubscriberCall` — The most events handed to a client-owned or webhook subscriber in one call during catch-up, replay and partition recovery.
- `maxEventsPerPage` — The most events in one page handed to a client reactor or reducer that declared page delivery, on every path.
- `maxBytesPerSubscriberCall` — The most bytes of event content, and for a reducer of the states it reduces from, handed to a client reactor or reducer that declared page delivery, in one call, on every path.
- `subscriptionReadyTimeout` — The timeout in seconds to wait for an event store subscription to become ready before returning to the client.
- `maxRetryAttempts` — The maximum number of retries that can be attempted on a failed observer partition.
- `backoffDelay` — The delay for attempting to retry a failed partition in seconds.
- `exponentialBackoffDelayFactor` — The retry delay exponential factor.
- `maximumBackoffDelay` — The max delay time in seconds for retrying a failed partition.
- `backoffScheduleSeconds` — The webhook retry delays in seconds.
- `retryBudget` — The webhook retry budget from the first attempt since quarantine was cleared.
- `quarantineOnFailedPartitionCount` — The threshold for quarantining an observer based on the number of failed partitions.
- `quarantineOnFailedPartitionPercentage` — The threshold for quarantining an observer based on the percentage of failed partitions.
- `definitionEvolution` — The policy for evolving read models when a projection or reducer definition changes: `Automatic`, `PartialOnly` or `Manual`.
- `generationPromotion` — The promotion gate for projection generations.
- `deploymentConditionGracePeriod` — How long the deployment condition must hold before promotion.
- `pendingGenerationAlertAfter` — How long a generation may remain pending before an alert is raised.
- `replayOnDefinitionChange` — Whether reactors and webhooks should automatically replay when their definition changes.
- `watchdogInterval` — The interval in seconds between watchdog checks on each observer.
- `stallWindow` — How long an observer's position must stay put while events it observes are waiting, and the end of the event sequence keeps advancing, before its measured progress is reported as stalled.
- `idleDeactivationAfter` — How many seconds an observer that has no subscription and no pending work stays resident before it is released.
- `durableSubscriptions` — Whether, and how, an observer records its subscription in its state document: `Off`, `Shadow` or `Release`.
- `dormantAfter` — How many seconds a subscribed observer that has nothing to do stays resident before it is released.
- `dormantKinds` — The kinds of subscription whose observer is released when dormant and woken from its durable record.
- `dormantSafetyNet` — How many seconds pass at most before the safety net of an appended events queue looks for observers it holds no live subscription for that have an event waiting.
- `dormantSafetyNetFullWake` — The most seconds between two wake-ups of an observer that stays without a live subscription after it was woken.
- `maxConcurrentWakes` — How many dormant observers one silo wakes at the same time.
- `maxConcurrentCatchUpJobs` — How many catch-up jobs run at the same time in one event store namespace.
- `dormantResumeMaxEvents` — How many events a woken observer may read and deliver from its cursor before the wake falls back to a catch-up job.
- `durableSubscriptionCheckInterval` — How often each appended events queue compared its live subscriptions with the stored durable ones.
- `unseenRemovalEnabled` — Whether the kernel removes client reactors and reducers that no client has subscribed to for UnseenRemovalAfter.
- `unseenRemovalAfter` — How long a client reactor or reducer can go without any client holding a subscription to it, in every namespace, before the kernel removes it and its records, when UnseenRemovalEnabled is on.
- `unseenRemovalSweepInterval` — How often each silo looks for client observers that have not been seen for UnseenRemovalAfter, when UnseenRemovalEnabled is on.
- `unseenRemovalBatchSize` — How many observers one storage read of the unseen-observer sweep covers.
- `statePersistenceBatchInterval` — The number of consecutive progress-only batches after which the observer's NextEventSequenceNumber is made durable.
- `writeCoalescingInterval` — The maximum time in seconds the observer holds back reported handled-event counts and the follow-up writes of partition failures before making them durable.
- `fanOutStrategy` — The strategy used to fan events out when multiple instances of the same client are connected.
- `maxCatchupRecoveryAttempts` — The maximum number of consecutive times the watchdog will recover an observer stuck "preparing catch-up" with no catch-up job driving it forward before giving up and quarantining the observer instead.

## externalServices

- `validation` — The destination validation mode: `Warn`, `Enforce`, `BlockLocalAddresses` or `BlockPrivateAddresses`.
- `allowInsecureHttp` — Whether HTTP is allowed in Development.
- `allowedHosts` — The globally allowed hosts, with exact hosts or wildcard subdomains such as *.example.com.
- `eventStoreAllowedHosts` — Host allow-lists keyed by event-store name.

## clustering.roles

- `eventSequences` — When `false`, this node leaves itself out when it places Event Sequences. Best-effort: another node can still place them here.
- `observers` — When `false`, this node leaves itself out when it places Observers. Best-effort: another node can still place them here.

## clustering.singleWriterLease

- `enabled` — Whether to enable the lease.
- `ttl` — The database lease lifetime, at least five seconds.
- `acquireTimeout` — How long startup may wait.
- `standby` — Whether a kernel waiting for the lease reports ready in standby, so platforms that start the replacement before stopping the old instance can complete a rollout.
- `standbyStartupTimeout` — How long, after taking the lease, a kernel in standby keeps reporting standby while it finishes starting.

## clustering

- `type` — The type of cluster membership to use: `Localhost`, `MongoDB` or `Sql`.
- `siloPort` — The port silo to silo communication happens on.
- `gatewayPort` — The port the silo's client gateway listens on.
- `gatewayEnabled` — Whether the Orleans client gateway is enabled.
- `tlsEnabled` — Whether silo to silo and gateway traffic is encrypted with the certificate from Tls.CertificatePath.
- `distributedGrainDirectoryEnabled` — Whether to opt into Orleans' experimental distributed grain directory, which is strongly consistent and prevents duplicate activations.
- `clusterId` — The cluster id - all nodes that should form one cluster must share it.
- `serviceId` — The service id - all nodes that should form one cluster must share it.
- `advertisedIP` — The IP address the silo advertises to other cluster members.
- `defunctSiloCleanupPeriod` — How often defunct silo entries are swept out of the cluster membership table when using ClusteringType.MongoDB or ClusteringType.Sql.
- `defunctSiloExpiration` — The age at which a defunct membership entry is removed by the sweep.
- `probeTimeout` — The interval between liveness probes and the timeout for each probe.
- `numMissedProbesLimit` — The number of missed probes before a silo is suspected to be down.
- `numVotesForDeathDeclaration` — The number of non-expired votes required to declare a silo down.
- `tableRefreshTimeout` — The interval between fetching membership table updates.
- `iAmAliveTablePublishTimeout` — The interval between publishing this silo's heartbeat to the membership table.
- `numProbedSilos` — The number of other silos each silo probes for liveness.
- `responseTimeout` — How long a grain call waits for its response before timing out.

## jobs

- `maxParallelSteps` — The maximum number of parallel job steps that can be executed concurrently.
- `maxActiveStepsPerJob` — The maximum number of steps a single job keeps active at once.
- `deadJobThreshold` — The time threshold for considering a job as dead in the water.
- `cleanupCadence` — The cleanup cadence for the scavenger process that removes dead jobs.
- `stepCheckpointBatchInterval` — The number of successfully handled events after which a replay/catch-up job step makes its progress checkpoint durable.
- `stepCheckpointFlushInterval` — How long a replay/catch-up job step may hold an unpersisted progress checkpoint before it is flushed regardless of how few batches have been reported.

## readModels

- `maxBatchSize` — The maximum number of items handled as one unit: events per subscriber call when replaying a projection, and documents per fenced sink write.
- `replayedVersionsToKeep` — The number of replayed read model versions to retain.
- `rollbackWindow` — How long retired generations keep following for rollback.
- `maxFollowingRetiredGenerations` — The maximum number of retired generations that keep following.
- `guardSinkWritesOnWatermark` — Whether a read model write is made conditional on the incoming event advancing the read model's last handled event sequence number.

## sinks

- `readModels` — The name of the configuration read models store to when they name no sink.
- `graphs` — The name of the configuration graphs store to when they name no sink.

## sinks.configurations.*

- `type` — The sink type: MongoDB or SQL for read models, Neo4j for graphs.
- `connectionDetails` — The connection string of a MongoDB or SQL sink.
- `connectionDetailsFile` — The path of a file holding the ConnectionDetails, for instance a mounted Kubernetes Secret.
- `server` — The server URI of a Neo4j sink, for instance bolt://neo4j:7687.
- `serverFile` — The path of a file holding the Server of a Neo4j sink, for instance a mounted Kubernetes Secret.
- `userName` — The optional user name a Neo4j sink authenticates with.
- `passwordSecret` — The name of the configuration key holding the password of a Neo4j sink.
- `passwordFile` — The path of a file holding the password of a Neo4j sink, for instance a mounted Kubernetes Secret.
- `databasePrefix` — The optional prefix of the database names of a Neo4j sink.
- `databaseMode` — How a Neo4j sink places the graphs of the event stores and namespaces: `PerNamespace` or `Single`.
- `singleDatabase` — The name of the database a Neo4j sink uses in Neo4jDatabaseMode.Single mode.
- `createIfMissing` — Whether a missing database is created on first use.

## forwardedHeaders

- `knownProxies` — The IP addresses of trusted immediate reverse proxies.
- `knownNetworks` — The CIDR ranges of trusted immediate reverse proxies.

## authentication.administratorRecovery

- `username` — The existing active user to grant administrator privilege.
- `nonce` — The unique, single-use audit nonce.
- `force` — Whether recovery is allowed even when an active administrator exists.

## authentication

- `enabled` — Whether authentication is enforced.
- `enforceAdministratorPolicyForOperations` — Whether to enforce administrator authorization for kernel-scoped administrator-policy operations instead of auditing would-be denials. System-store operations and administrator management always require an administrator.
- `enforceDestructiveOperations` — Whether to refuse non-administrators the destructive operations: compliance key deletion and key re-allowance that would reach event stores other than the requested one, and the destructive System-store operational recovery operations.
- `enforceStoreEntitlements` — Whether to enforce explicit event store entitlements.
- `authority` — The authentication authority URL.
- `audience` — The audience external-authority access tokens must target.
- `requireHttpsMetadata` — Whether external-authority metadata must use HTTPS.
- `defaultAdminUsername` — The default admin username used when AdminUser is not configured or its AdminUserBootstrapConfig.Username is empty.
- `initialAdminSetupToken` — An optional operator-provided token for initial administrator setup.
- `defaultAdminPassword` — Development image only: the default admin password. A production image ignores it and logs a warning; use `adminUser.password`.

## authentication.eventStoreAccess[]

- `issuer` — The exact issuer.
- `subject` — The exact subject or client identifier.
- `isClient` — Whether the subject is a client identifier rather than a token subject.
- `eventStore`, `allEventStores`, `namespace`, `access` — The grant, as in `clients[].eventStores[]`.

## authentication.externalAdministratorClaim

- `type` — The exact, case-sensitive claim type, for example "roles".
- `value` — The exact, case-sensitive claim value, for example "chronicle-admin".

## authentication.externalApplicationClaim

- `type` — The exact, case-sensitive claim type an external authority puts only on application tokens, for example "idtyp".
- `value` — The exact, case-sensitive claim value, for example "app". Unset, `federation.enrollment.applications` and `federation.hosted.applications` grant nothing with an external authority.

## authentication.adminUser

- `username` — The admin username.
- `password` — The admin password in plaintext.
- `email` — The admin user's email address.
- `requirePasswordChangeOnFirstLogin` — Whether the admin user is required to change their password on their first login.

## authentication.signInThrottling

- `maxFailedAttempts` — The number of failures per username/address before lockout.
- `maxFailedAttemptsPerUsername` — The username-wide failure ceiling across addresses.
- `windowSeconds` — The failure window in seconds.
- `lockoutSeconds` — The lockout duration in seconds.
- `maxTrackedEntries` — The maximum counters in each of the username and username/address tables.

## authentication.http

- `mode` — How HTTP callers are authenticated: `Chronicle` or `TrustedProxy`.

## authentication.http.trustedProxy

- `knownProxies` — The IP addresses of the proxies whose identity headers are trusted.
- `knownNetworks` — The CIDR ranges of the proxies whose identity headers are trusted.
- `trustLoopback` — Whether a proxy connecting over loopback - a sidecar in the same pod or container - is trusted.
- `userHeader` — The header carrying the authenticated user's stable identifier.
- `emailHeader` — The header carrying the authenticated user's email address, if any.
- `nameHeader` — The header carrying the authenticated user's display name, if any.
- `groupsHeader` — The header carrying the authenticated user's comma-separated groups, if any.
- `administratorGroup` — The group that makes a proxy-authenticated user a Chronicle administrator.
- `issuer` — The issuer given to proxy-authenticated users.
- `sharedSecret` — A secret the proxy must send in SharedSecretHeader.
- `sharedSecretHeader` — The header carrying SharedSecret.
- `signOutUrl` — The address the Workbench sends the user to when they sign out, for example the proxy's sign-out endpoint.

## encryptionCertificate

- `certificatePath` — The path to the certificate file (.pfx) for encrypting Data Protection keys.
- `certificatePassword` — The password for the certificate file.

## encryptionCertificate.previous[]

- `certificatePath` — The path to the certificate file (.pfx) that was previously active.
- `certificatePassword` — The password for the certificate file.

## patternDetection

- `enabled` — Whether pattern capture is on for event stores and namespaces that have no entry in Overrides.
- `overrides` — Whether pattern capture is on for a given event store or namespace, overriding Enabled.
- `facets` — The facets that take part in the mined itemset key.
- `maximumCombinationSize` — The largest number of facets a mined itemset may combine.
- `error` — The Lossy Counting error parameter, bounding how far a counted frequency may lag the true one.
- `minimumSupport` — The smallest share of observed events an itemset must hold to survive as a pattern.
- `minimumConfidence` — The smallest confidence an itemset must hold to survive as a pattern.
- `decayFactor` — The daily decay applied to the weight of an itemset that has gone unseen.
- `persistenceInterval` — How many seconds pass between persisting the scopes mining has touched.

## workbench

- `basePath` — The path the Workbench is served under, for a deployment behind a reverse proxy that routes by path.

## tls

- `enabled` — Whether TLS is enabled.
- `certificatePath` — The path to the certificate file for TLS.
- `certificatePassword` — The password for the certificate file.

## federation

- `enabled` — Whether the federation listener is enabled.
- `port` — The port of the federation listener.
- `certificatePath` — The path to the PKCS#12 certificate file the federation listener presents.
- `certificatePasswordPath` — The path to a file holding the certificate password.

## federation.certificates.*

- `path` — The path to the PKCS#12 file.
- `passwordPath` — The path to a file holding the password.

## federation.bindings.*

- `logicalSource` — The logical source name consumer code refers to.
- `endpoint` — The peer federation endpoint.
- `serverPin` — The pinned server certificate, sha256:<base64>.
- `clientCertificate` — The name of the entry in Federation.Certificates to present.
- `remoteEventStore` — The event store on the peer.
- `remoteNamespace` — The namespace on the peer.
- `targetEventStore` — The local event store whose inbox receives the events.
- `targetNamespace` — The local namespace.

## federation.grants.*

- `clientPin` — The pinned client certificate of the peer, sha256:<base64>.
- `eventStore` — The local event store whose outbox the peer may read.
- `namespaces` — The namespaces the peer may read.
- `allPublic` — Whether the grant covers all public event types.
- `eventTypes` — The specific event types granted when AllPublic is false.

## federation.hosted

- `enabled` — Whether this kernel acts as the federation certificate authority and accepts enrollments.
- `publicEndpoint` — The public https endpoint peers reach the federation listener on, which is put in every enrollment code.
- `trustDomain` — The trust domain of the identities this kernel issues, spiffe://<trust-domain>/customer/<id>/kernel/<instance>.
- `certificateLifetime` — The lifetime of the certificates issued to peers.
- `enrollmentLifetime` — How long an enrollment code can be redeemed.
- `listenerCertificateLifetime` — The lifetime of the listener certificate this kernel issues itself when Federation.CertificatePath is not set.
- `applications` — The client ids of applications that are granted only the kernel capability to manage this kernel's hosted federation: creating, listing and revoking enrollments, listing issued certificates, and managing and reading subject policies and links.
- `requestsPerMinutePerSource` — How many enrollment and renewal requests one source address may make per minute.
- `keyEncryptionKeyPath` — The path to a file holding the key-encryption key, 32 random bytes base64 encoded, that wraps the private keys federation holds.
- `previousKeyEncryptionKeyPath` — The path to the previous key-encryption key, which stays readable while keys wrapped under it still exist.
- `maxConcurrentEnrollmentRequests` — How many enrollment requests the pre-authentication enrollment routes serve at once.
- `maxConcurrentRenewalRequests` — How many renewal requests are served at once.

## federation.enrollment

- `codePath` — The path to a file holding an enrollment code to redeem at startup when this kernel is not yet enrolled.
- `allowedHosts` — The hosts an enrollment code may name as the authority endpoint.
- `allowRestrictedAddresses` — Whether an enrollment endpoint may resolve to a loopback, link-local, cloud metadata, unspecified or otherwise internal-only address.
- `failureDuration` — How long every failed attempt to reach the authority takes, so that an unreachable endpoint, a refused one and a wrong one look alike.
- `renewalCheckInterval` — How often the kernel checks whether its certificate is due for renewal.
- `applications` — The client ids of applications that are granted only the kernel capability to redeem an enrollment code and read the enrollment status of this kernel.

## federation.dial

- `enabled` — Whether this kernel dials the authority it enrolled with.
- `eventStore` — The local event store whose inbox receives the authority's events, and whose outbox is served to the authority.
- `namespace` — The local namespace.
- `logicalSource` — The logical source name local consumer code refers to the authority by, in its event store subscriptions.
- `serve` — Whether this kernel also serves its own public outbox to the authority over the same connection.
- `serveEventTypes` — The event types served to the authority.

## federation.limits

- `maxBatchSize` — The maximum number of events returned by one pull.
- `maxEventsPerSecond` — The maximum number of events a link may be served per second.
- `maxBytesPerSecond` — The maximum number of content bytes a link may be served per second.
- `maxBatchBytes` — The maximum number of content bytes in one batch a dialer delivers to this kernel.
- `maxEventContentBytes` — The maximum number of content bytes in one event a dialer delivers to this kernel.

## clients[].eventStores[]

- `eventStore` — The event store, when not covering all ordinary stores.
- `allEventStores` — Whether every ordinary event store is covered.
- `namespace` — The namespace, or null for every namespace.
- `access` — The explicit access flags: a combination of `Read`, `Append` and `Manage`.

## clients[]

- `clientId` — The client identifier.
- `clientSecret` — The client secret in plaintext.

## storage.connectionResolution.identity

Uses the same option structure as `storage.connectionResolution.connection`.

## compliance.encryption.storage

- `type` — The dedicated key store: `vault` (HashiCorp Vault) or `azure-key-vault`.
- `connectionDetails` — The Vault address or the Azure Key Vault URI.
