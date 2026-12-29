<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/troubleshooting.md -->
# Symptom to kernel setting

Find the symptom, check the setting, then read the linked reference before
changing it. Client-side connection problems belong to the
`cratis-chronicle-connect-application` skill.

| Symptom | Likely cause | Look at |
| --- | --- | --- |
| Production container exits at start mentioning a certificate | No TLS or encryption certificate configured | `tls.certificatePath`, `encryptionCertificate.certificatePath` in [network and TLS](network-and-tls.md) |
| Container exits at start mentioning the authority | TLS is off and no external HTTPS authority is set | `authentication.authority` in [authentication](authentication.md) |
| `/health/live` is 200 but `/health/ready` stays 503 | Storage unreachable, startup still running, or another kernel holds the single-writer lease | Storage connection; [upgrade and recovery](upgrade-and-recovery.md) |
| A renewed TLS certificate is not served | The Secret is mounted with `subPath`, the password changed, the new file is unreadable (one error per run of failures) or not a valid PFX (one error per content change), or an older kernel missed a symlink-delivered renewal | Certificate renewal in [network and TLS](network-and-tls.md) |
| Probe fails with a TLS error | The probe cannot validate the kernel certificate | `health.port` with `health.tls: false` and `health.exclusive: true` |
| Probe fails behind a TLS-terminating proxy | The main port speaks only cleartext HTTP/2 when TLS is off | A dedicated `health.port` |
| Appends fail with a transaction error on MongoDB | MongoDB is a standalone server | Use a replica set; [storage](storage.md) |
| The kernel starts on an empty store | Wrong `storage.connectionDetails`, a different `databaseNamePrefix`, or container-local storage was lost | [Storage](storage.md) |
| Startup or the first use of a new event store or namespace fails with `DatabaseDoesNotExist` or `SchemaDoesNotExist` | `storage.createIfMissing` is `false` and the named database or schema was not provisioned | Provision what the message names before it is first used, or set `createIfMissing` to `true`; [storage](storage.md) |
| SQL Server fails with `DefaultSchemaMismatch` | The schema the kernel resolved for that database (`storage.schema`, or the one from `storage.connectionResolution`) differs from the default schema of the user it connects as, and SQL Server puts unqualified tables in the user's default schema | Run `ALTER USER [user] WITH DEFAULT_SCHEMA = [schema]` with the schema the message names, for every user the kernel connects as; [storage](storage.md) |
| `ResourceExhausted` on a large append or query | A gRPC message size limit | `maxReceiveMessageSize`, `maxSendMessageSize`, and the client's matching limit |
| The Workbench returns 404 | `features.workbench` or `features.api` is off, or the base path is wrong | [Configuration reference](configuration.md); `workbench.basePath` |
| The Workbench or API returns 401 for everything | No administrator set up yet, or a token from an authority the kernel does not trust | [Authentication](authentication.md) |
| A client gets an authentication error with correct credentials | No matching entry in `clients` and no application added | [Authentication](authentication.md) |
| Sign-in locked out | Sign-in throttling | `authentication.signInThrottling` |
| Client address or scheme is wrong behind a proxy | The proxy is not trusted | `forwardedHeaders.knownProxies` or `knownNetworks` |
| Partitions fail with kind `Timeout` | Handlers are slower than the subscriber timeout, or batches are too large | First lower `observers.maxEventsPerSubscriberCall`; only then raise `observers.subscriberTimeout` if needed. Do not raise `clustering.responseTimeout` to fix this; it affects every cluster call |
| A failed partition stops retrying | The retry budget is used up | `observers.maxRetryAttempts`, or `observerRetryOverrides` for that observer |
| A whole observer is quarantined | A quarantine threshold was reached, or catch-up kept failing to start | `observers.quarantineOnFailedPartitionCount`, `quarantineOnFailedPartitionPercentage`, `maxCatchupRecoveryAttempts` |
| A read model did not rebuild after its projection changed | Definition evolution is not `Automatic`; a recommendation is waiting | `observers.definitionEvolution` |
| A reactor did not replay after its definition changed | That is the default | `observers.replayOnDefinitionChange` |
| Replays starve live traffic | Too many job steps in parallel | `jobs.maxParallelSteps`, `observers.maxConcurrentPartitions` |
| PostgreSQL reports too many connections | One pool per database adds up | `storage.postgreSqlPooling` in [storage](storage.md) |
| A webhook registers but nothing is delivered | Destination validation blocked the target | [Webhook delivery](webhooks.md) |
| A node is killed during shutdown | The stop grace period is shorter than the drain | `shutdown.drainTimeout`, `shutdown.hostShutdownReserve` and the container's grace period |
| Nodes do not form a cluster | Different `clusterId` or `serviceId`, `Localhost` clustering, or blocked silo ports | Clustering in the [configuration reference](configuration.md) |
| Warning `Observer may have skipped N event(s) of partition P ... (<reason>)` | A suspicion, not proof; see below | The partition's state or side effect |

## Observer may have skipped events

The warning means the observer's position moved past a live event without any
delivery path it saw covering it. A catch-up may still have delivered the
event, and a late live copy can describe an event already handled. The reason
says how: `HeldBackWhilePreparingCatchUp`, `HeldBackWhileReplaying` and
`HeldBackWhileCatchingUp` mean the event arrived while the observer was in that
state, was held back, and the position later moved past it.
`PassedByPartitionJob` means another partition's job had already moved the
position beyond it.

1. Check whether that partition's read model or side effect reflects the event.
2. Repair only that partition, and only if the effect is missing:
   `cratis chronicle observers replay-partition` replays the partition from its
   first event, so a reactor's handlers re-run its whole history except
   `[OnceOnly]` handlers, which replay skips. Do not replay the whole observer
   for this.
3. Alert on the counters, not the log. The warning is rate-limited to 10 per
   observer (or per queue) per minute; the counter
   `chronicle-observer-events-suspected-skipped` (and
   `chronicle-appended-events-queue-suspected-undelivered-events` for failed
   dispatches) counts every suspicion and has a series only after the first.
   These are the default `Legacy` metric names; see `cratis-observability` for
   the `Convention` names.
