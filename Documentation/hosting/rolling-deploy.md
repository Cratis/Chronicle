---
title: Roll out Chronicle upgrades to a multi-node cluster
description: Check Chronicle version compatibility, back up SQL storage and replace cluster nodes one at a time, using readiness probes to control traffic.
---

Upgrade a multi-node Chronicle cluster one node at a time only when the old and new releases can run together. Check compatibility before replacing a node, back up the databases and wait for each replacement to become ready before continuing. A rolling upgrade does not guarantee uninterrupted service.

The [compatibility check](#check-that-the-two-versions-can-share-a-cluster) applies to both `MongoDB` and `Sql` clustering. The SQL migration steps cover Azure SQL (`MsSql`) and Azure Database for PostgreSQL (`PostgreSql`) with `Cratis__Chronicle__Clustering__Type=Sql`, where a starting node can change the shared database schema. Review the [rollout limits](#what-chronicle-does-not-provide) when planning the upgrade.

## Prerequisites

- A running multi-node cluster, such as one set up as described in [Plan for availability](azure.md#plan-for-availability): the same clustering type on every node, one shared cluster database, and the same `clusterId` and `serviceId`.
- A way to replace nodes one at a time, such as a Kubernetes `Deployment` or an Azure Container Apps revision with controlled overlap.
- A backup of the database taken before the rollout. Chronicle can apply schema migrations when a new node starts, and it has no command to roll them back.

## Supported source releases

When upgrading from a version before 19.115.0, stop all nodes, or keep public client traffic off the cluster until every node runs 19.115.0.

Deployments that keep encryption keys in HashiCorp Vault or Azure Key Vault stop all nodes for the upgrade that gives new keys their own names, because an earlier node still writes keys under the earlier names.

A SQL Server deployment that keeps encryption keys in SQL stops all nodes for the release that compares key identifiers exactly, or applies it with `--migrate-only` first. See [encryption key identifiers on SQL Server](configuration/compliance-storage.md#encryption-key-identifiers-on-sql-server).

Rolling upgrades are supported from 19.111 onward, except that SQL Server storage requires 19.115.1 or later. Releases before 19.115 cannot connect to SQL Server, and 19.115.0 is listed as unusable in `.github/rolling-upgrade-unusable-releases.txt` because its administrator roster can deadlock on the Data Protection key ring (#5485). Upgrading from an older release needs a stop-all upgrade: stop every silo, then start the new release. Older releases lack the patch-manager handover or have changed grain interfaces that prevent the old and new silos from exchanging calls.

## Check that the two versions can share a cluster

While nodes are being replaced, nodes of the old version and of the new one form one Orleans cluster and call each other's grains. That only works when the new version still serves every grain call the old version makes. When it does not, the first new node stops during startup, and the rollout stalls with the old nodes still running.

Check the release notes for your source and target versions before using this table. Compatibility exceptions require a stop-all upgrade even within one major version. The current compatibility waiver names `v19.123.0`: job and job-step identifiers moved from `Cratis.Orleans` to `Cratis.Choreography`, changing grain wire identities. Let running jobs settle before upgrading from that release, then stop all nodes before starting the new version. The waivers also name `v19.187.0`, `v19.188.0` and `v19.189.0`: kernel grain payloads moved to generated Orleans serializers, client reactors and reducers stopped being grains, and several observer, queue and projection-manager grain methods changed signature. Stop all nodes before upgrading from those releases to the next one. A release can also need a stop-all upgrade because of what it stores: see [read models written exactly once to SQL](#read-models-written-exactly-once-to-sql).

For releases without a compatibility exception, use this table:

| Upgrading | Within one major | How to upgrade |
| --- | --- | --- |
| From 19.111 or later (19.115.1 or later for SQL Server) | Yes | Replace nodes one at a time. Releases are checked in CI against the release before them. |
| From a 19.x release before 19.111 | Yes | Stop every node, then start the new version. Older releases lack the patch-manager handover or have incompatible grain calls. |
| From a release before 19.123.1 to 19.123.1 or later | No | Stop every node, then start the new version. The serializers were renamed from `Cratis.Orleans` to `Cratis.Choreography` in 19.123.1, and a node of either side cannot read a concept value written by the other. Replacing nodes one at a time crash-loops the new node and fills the old nodes with grain errors. A new node that finds such a release in the cluster logs a critical message and stops. |
| To a release whose notes say `requires a stop-start deploy` | No | Stop every node, then start the new version. The release changes a grain contract, so it cannot share a cluster with the one before it. See [Stop-start releases](#stop-start-releases). |
| To a new major | No | Stop every node, then start the new version. A major release may change grain calls. |

### Stop-start releases

A minor or patch release can change a kernel-internal grain contract. When it does, its release notes carry exactly this sentence, so you can search for it:

```text
Requires a stop-start deploy: this release cannot share a cluster with <previous release>.
```

The client gRPC contract and the stored data stay compatible, so clients and storage need nothing special. Only the nodes cannot overlap. Make your deploy tooling treat such a release as stop-start: no overlap and no rolling replace. The repository records the same fact for tooling in `.github/grain-compatibility-waivers.txt`, which names the earlier release each such release cannot share a cluster with.

The procedure is the one below: stop every node, then start the new version.

To stop every node in Kubernetes, scale the deployment to zero and back, or use the `Recreate` strategy for that one upgrade. In Azure Container Apps, use single revision mode with no overlap. Stopping the old nodes first is safe; it is the overlap that fails.

A new node that meets an incompatible version logs a critical message naming the startup step and saying a full stop is needed, then stops:

```text
Startup step 'DiscoverAndRegisterKernelProjections' failed because a silo in this cluster most likely runs a Chronicle release this one cannot exchange grain calls with.
```

The exception beneath it is a `TypeLoadException` such as `Unable to resolve type alias "("inv",[Orleans.Runtime.GrainReference],[Cratis.Chronicle.Projections.IProjectionsManager,Cratis.Chronicle.Core],"F436C56F")"`. Versions before 19.107.0 show only the exception. Either way, roll back the new node, then stop every node and start the new version.

### Read models written exactly once to SQL

This applies to read models in a SQL sink: PostgreSQL, SQL Server or SQLite. The sink decides, not the store the kernel uses. A SQL sink on a kernel that stores events in MongoDB is affected. A MongoDB sink is not, also when the kernel stores events in SQL.

When events from several event sources update the same read model, Chronicle records which events it has applied, so that an event delivered again is not applied twice. The release that introduces this change records it for each SQL table instead of for each read model, and does not use the records of earlier releases. Stop every node for the upgrade, and for a rollback: an older node promotes a replay without moving the new records.

- **Before the upgrade**, let open replays finish and stop every node cleanly. The upgrade does not make a read model skip an event. Any event from before the upgrade that is delivered again can be applied twice, so a value can be too high until you replay the projection. A clean stop makes this unlikely.
- **Before a rollback**, let open replays finish. If one cannot finish, [delete its replay job](../jobs/index.mdx#stop-resume-and-delete) before you stop the nodes, and start the replay again on the older release. Otherwise the older release resumes it. The older release does not see the new records, so an event delivered again after the rollback can also be applied twice.
- **After a rollback**, let every replay finish before upgrading again. Releases before 19.269.0 delete the read model before its records, so an interrupted replay can leave records behind without the read model. If a replay was resumed on the older release, or interrupted on a release before 19.269.0, replay that projection after the next upgrade. Otherwise its read model can miss events that are delivered again.

#### Long container names on PostgreSQL

PostgreSQL limits table names to 63 bytes. The same release gives names that do not fit a new form, described in [read models](configuration/read-models.md#what-a-revert-container-is). SQL Server and SQLite keep the full names.

- **Replays on the older release.** Do not replay a read model whose container name is longer than 56 bytes on the older release, whether or not you have upgraded before. The replay never finishes, and the read model gets no new events from then on. Its table keeps the values from before the replay. Deleting the replay job or restarting the older release does not solve it. Upgrade instead: the newer release starts the replay again by itself, and the read model catches up. Then drop the empty `replay-` table that the older release left behind.
- **Upgrade with an open replay.** A read model whose container name is longer than 56 bytes now rebuilds in a differently named table. A replay job of it that was still running before the upgrade is not resumed or promoted, and is held. Delete the job, then start the replay again. A leftover table with the old name is not used. Drop it only when no replay is open and it is not a read model's own table.
- **Backups after a rollback.** When the container name is longer than 39 bytes, the older release does not find the backups that the newer release made. Its retention removes the occurrence record but leaves the table, and a later upgrade does not remove it either. Drop such a table yourself when you no longer need it.
- **Container names of 63 bytes or more.** The older release shortens the backup name to the name of the live table. The newer release records a claim that makes the older release skip that table during retention, so you do not need to raise `replayedVersionsToKeep` for replays the newer release completed. The older release still cannot replay such a read model. It also refuses a replay whose backup name shortens to a claimed table of another read model. Replay these read models after the next upgrade.
- **Tables without a claim.** A claim exists only when the newer release completed a replay that reaches the table. A read model added after that replay has none, so the older release can remove its table during retention if a shortened backup name matches it. If you have such a read model, raise `replayedVersionsToKeep` in the configuration of the older release before the rollback.
- **Removing a claimed table after rollback.** The older release also skips claimed read model tables when removing a branch, and refuses to discard a rehearsal if that would remove a claimed table. A leftover table still holds its data. After confirming that nothing uses the table and you no longer need its data, drop it by hand.

### External service credentials

From 19.283.0 the credentials of an [external service](../external-services/index.mdx#credentials-are-encrypted-at-rest) are stored encrypted, and the upgrade patch `EncryptExternalServiceCredentials` encrypts the existing ones. A node of an earlier release cannot read an encrypted value, so a call through a service whose credential an upgraded node wrote can fail on an old node. During a rolling upgrade, do not register or change services that carry credentials until every node runs 19.283.0, and make sure the encryption certificate is configured first: a production kernel without one refuses to register such a service. See [Upgrading to 19.283.0](../upgrading/index.md#external-services-in-192830). A node of an earlier release does not know secret declarations, so register services that use [stored secrets](configuration/secrets.mdx) only after every node is upgraded.

## Roll out administrator authorization

Keep `Authentication.EnforceAdministratorPolicyForOperations=false` on every node while replacing nodes
with the administrator-policy release. Existing operational calls other than System-store operations then remain in audit mode.
System-store reads and operations always require an administrator on upgraded nodes, regardless of this flag.
Nodes that have not been upgraded retain their earlier behaviour. The new
administrator-management service is always enforced on upgraded nodes when authentication is enabled;
old nodes do not expose that service.

After every node has been upgraded, review the would-deny warnings for user/application management,
and other administrator-policy operations. Confirm that the operators who need those operations
are active administrators, and obtain fresh user sessions carrying `chronicle_principal=user`. Refresh
OpenIddict user tokens or sign in again for existing cookie and Identity bearer sessions. Applications
cannot acquire administrator privilege, even if their token subject matches an administrator's identifier.

Only then set `Authentication.EnforceAdministratorPolicyForOperations=true` consistently across the
cluster. During a staggered configuration change, a call can still be audited rather than denied on a
node that retains audit mode. This does not apply to System-store operations, which are always enforced on upgraded nodes.
For other administrator-policy operations, enforcement is not cluster-wide until every node has the setting. Application-store
operations are unaffected. See [Administrator authorization](configuration/authentication.md#administrator-authorization)
for the configuration and external-authority limitations, and [The System event store](system-event-store.md) for recovery guidance.

Every release that includes the administrator roster must recognize `GrantReason.AdministratorGrant`
(value `3`) before administrator-management grants are written. A node whose enum converter does not
recognize a persisted reason cannot safely replay that history. Do not roll back to such a version after
writing those grants. A roster without active administrators must be recovered through the server-local
recovery configuration, not by disabling policy enforcement on a reachable node.

## Branch and rehearsal merges

Pause branch and rehearsal merges during the rolling upgrade. Resume them only after every silo runs the upgraded version: older silos can acknowledge an append before its sequence is recorded for merge discovery.

The merge guarantee requires a single activation per event sequence. Enable `Cratis__Chronicle__Clustering__DistributedGrainDirectoryEnabled=true` on all silos before relying on this guarantee. Changing directory mode requires stopping all silos and restarting them together; do not change it during a rolling upgrade. This does not fence writes from duplicate activations at the storage layer.

## Connection reservation in a mixed-version cluster

Updated nodes reserve a connection id across the cluster through a new grain. Nodes that have not been
updated neither host this grain nor call it, so a connection id opened on such a node is not part of the
reservation. Until every node is updated, the cluster-wide reservation is therefore incomplete, and each
node still applies its own local connection ownership. Once the last older node is replaced, the
reservation covers every connection. No action is needed beyond completing the rollout.

## Projection futures

During a mixed-version upgrade, deferred projection events still use the old format, which can retain released `[PII]` and `[Encrypted]` values. New projection futures start using event references only after every active silo reports a release at or above the projection-future compatibility floor. The silos can run different releases, so later rolling upgrades keep using references. The release does not rewrite existing futures, and you can upgrade one node at a time.

Once the cluster stores a reference, do not downgrade below the floor while references are pending or parked. An older release cannot resolve them. If a downgrade leaves references unresolved, upgrade the full cluster again or replay the affected projection on the older release to rebuild its state from the event sequence.

Do not start a node with an older release after the whole cluster has been upgraded, because that is a downgrade too. While the older node is active, the other nodes store new projection futures in the old format again. They still resolve the references that are already stored, but the older node does not see them. If the older node handles the parent event, the waiting child is added at the next event for that read model on an upgraded node, or when the projection is replayed.

Chronicle reads the referenced event again when it resolves a reference. If the event cannot be found, or the projection has moved to another event sequence since the reference was stored, the reference stays pending and Chronicle logs a warning with the future, its sequence number and the projection. After a failed read, Chronicle tries again when an event that can create the parent arrives, or when an event arrives a minute or more after the failed read. If the read failed while Chronicle handled an event that can create the parent, it tries again on the next event. A reference to a redacted event is removed.

A projection future in the old format does not record which event sequence it came from. When its parent arrives, Chronicle reads the event with the same sequence number from the projection's current event sequence, and adds the child only if that event has the same event type and event source. The event type generation is not compared, so a future stored before an event type changed is still added. If that event has been redacted, the future is removed when the event source and the original event type match. If the event is a different one, or cannot be found, the future stays pending and Chronicle logs a warning. A failed read is tried again in the same way as for a reference. A future that stays pending does not change the read model. If the read model looks incomplete, replay the projection to rebuild the read model from its current event sequence. A child whose event is only in the earlier sequence is not added.

Chronicle removes parked content that belongs to an erased person while the projection is active. If the projection is inactive, the content stays stored until the next activation. If the projection never activates again, the content stays stored.

## Know what a starting node does

Every node runs the same startup sequence. In the default `SchemaMode=Migrate` mode, `ClusterDbContextMigrator` prepares the cluster database before the node joins, including the membership table used by SQL clustering.

Database locks serialize migrations: `sp_getapplock` on SQL Server and `pg_advisory_lock` on PostgreSQL. A node that cannot obtain the lock within five minutes fails with `DatabaseSchemaLockNotAcquired`. When several nodes start together, one migrates while the others wait, then check whether the schema is current.

Event store and namespace databases migrate on first access rather than all at startup. The first request that touches a database needing migration can therefore perform schema work while the cluster is serving traffic. To apply versioned migrations before that point, use the separate migration step described below.

Once the silo is active, `ChronicleServerStartupTask` registers event types, the system reactors and the kernel projections, resumes persisted jobs, and bootstraps the administrator and clients. Kernel projection registration and job resumption each have a shared budget of one minute and 30 seconds respectively; what is not done when a budget ends continues in the background. These are the steps that decide whether the node serves requests correctly, so they are the only ones the node waits for before it reports ready. Each logs one line with its duration, and one line gives the total. Transient failures get up to five attempts, with waits of 2, 4, 8 and 16 seconds between attempts in addition to Orleans' response timeout. Most exhausted startup steps stop the host. Kernel projection registration can instead defer transient failures to background retries; incompatible-release failures still stop startup.

A call that times out against this node itself, or against a sibling the cluster reports as active, is not counted as an attempt. That node is up and busy catching up, and restarting would only restart the same backlog, so the step waits for it: the node stays running and not ready, and logs every wait. The wait ends when the call succeeds, at shutdown, or once `startup.busySiloWaitLimit` (two hours by default) has passed. After the limit the step stops the host like any exhausted step. See [Busy silos at startup](configuration/root-properties.md#busy-silos-at-startup).

Work that only warms grains, which may be hosted on other nodes, runs in the background after the node is ready: reconciling lifecycle occurrences, restoring client subscriptions, ensuring read models, webhooks and captures, registering persisted projection definitions, and rehydrating event sequences and observers for every namespace, plus any jobs not resumed within the budget. Namespaces are processed four at a time. A step that fails, for instance by timing out against a busy node, is retried in later passes with waits of 5 seconds doubling up to 2 minutes, for at most six passes. The log records progress for each event store and one summary line with the duration. Grains activate and repair themselves on first use, and the engine compiles a projection from storage when it is first needed, so a request that arrives before this work finishes is served correctly; the work only makes it faster. Every step is idempotent, so two nodes doing it at once is harmless, and shutdown stops it without waiting for pending calls. If it gives up, a warning says so and the next restart repeats it.

## Roll out the new version

### 1. Take a backup and read the release notes

Look for schema changes in the release notes. A release that only adds tables or columns is the easy case. A release that removes or renames a column, or tightens a constraint, is the one to plan, because nodes still running the old version keep using the schema the new node has already changed.

### 2. Upgrade one node first

By default (`SchemaMode=Migrate`), the first node that starts on the new version performs the migrations. To apply them as a separate deployment step instead, run the new version with `--migrate-only` before the rollout and start the nodes with `SchemaMode=Verify`; see [SQL schema operations](configuration/sql-schema-operations.md). Either way, replace one node, and wait until it logs that it started successfully before replacing the next:

```text
Cratis Chronicle Server started successfully - ready and listening on port 35000 for gRPC (HTTP/2) and Workbench, API and OAuth (HTTP/1.1)
```

The server writes this line when the host has finished starting, which includes the startup task above. If the node fails instead, read the failure in step 6 before you continue.

### 3. Replace the remaining nodes one at a time

SQL nodes from the supported source releases read revised content during the rollout; revisions made by earlier nodes are served but are not recorded in revision history. Originals already overwritten by a revision before this release are lost and are not backfilled; such events report no original content.

Allow one node to be unavailable at a time. In Kubernetes, set `maxUnavailable: 1` on the rolling update strategy and set `maxSurge` to a small number. Replacing nodes one at a time keeps the cluster membership changing slowly enough for the remaining silos to agree on who is alive.

During the rollout, nodes on the old version and on the new version run in the same Orleans cluster and call each other's grains. When the [two versions can share a cluster](#check-that-the-two-versions-can-share-a-cluster), Orleans routes each call to a node that understands it, and a grain may move from an old node to a new one partway through the rollout. Keep the window short anyway, and do not leave a cluster in a mixed state overnight: a grain that moves is deactivated and reactivated, and every move costs time.

### 4. Give nodes time to start and stop

A node binds its listeners before starting its silo, so a schema lock wait or startup retries do not prevent startup and liveness probes from succeeding. Keep the node out of traffic until readiness succeeds.

- **Startup probe.** Use `tcpSocket` on port 35000 or an HTTP probe on `/health/live`. Raising `failureThreshold` is not the fix for backlog-dependent startup restarts; do not use readiness as the startup probe.
- **Liveness probe.** Use `/health/live`, which remains successful while the silo is starting, including while waiting on a schema lock.
- **Shutdown.** The Chronicle images forward `SIGTERM` to the kernel, which then leaves the cluster in an orderly way. The host allows 13 seconds for that graceful stop by default: an 8-second observer drain (`shutdown.drainTimeout`, `Cratis__Chronicle__Shutdown__DrainTimeout`) plus a 5-second reserve for the silo stop, reminders and hosted services (`shutdown.hostShutdownReserve`, `Cratis__Chronicle__Shutdown__HostShutdownReserve`); both are configurable, see [Root properties](configuration/root-properties.md). Pair the platform's termination grace period with the whole host stop plus margin. Raising the grace period does not extend the host's own timer; raise the shutdown settings for that. Docker waits only 10 seconds by default before killing the container, which is less than the host stop, so give the container at least 30 seconds: `docker stop --time 30`, or `stop_grace_period: 30s` in Docker Compose. In Kubernetes, keep `terminationGracePeriodSeconds` at 30 seconds or more (30 is the default). The server treats a signal during startup as an orderly stop.
- **Defunct entries.** A node that restarts joins as a new silo and never reuses an old identity. Old entries stay in the membership table until the sweep removes them. `defunctSiloExpiration` defaults to three hours and `defunctSiloCleanupPeriod` to one hour. They only control cleanup of dead entries, so do not raise them to make a rollout safer. See [Clustering](configuration/clustering.md).

Orleans' own failure detection settings, such as probe timeouts and the number of missed probes, are not exposed by Chronicle's configuration. Chronicle sets only the defunct-silo cleanup and the response timeout. If a node restarts slowly, raise `clustering.responseTimeout` (`Cratis__Chronicle__Clustering__ResponseTimeout`, default 30 seconds), which governs how long the startup grain calls wait.

### 5. Probe the right thing

Use `/health` (or `/health/ready`) on the main or dedicated [health port](configuration/health-endpoint.md) for readiness. It returns 503 until the silo startup task has finished and the host has started, and becomes unready when shutdown begins. It also runs existing storage health checks, including the cluster database check for SQL clustering; it does not cover every event store and namespace database.

Use `/health/live` for liveness, not `/health`. A TCP connection or successful liveness check means only that the listener is accepting requests. While unready, non-health traffic receives HTTP 503 with `Retry-After` or gRPC `Unavailable`, including Workbench traffic. Wait for readiness before replacing the next node; background catch-up may continue after readiness succeeds.

### 6. Handle a node that does not come up

- **`DatabaseSchemaLockNotAcquired`.** Another node held the schema lock for more than 5 minutes. Look for a migration that is still running, or a node that crashed while holding it, and let the orchestrator restart the waiting node. Do not start more nodes meanwhile.
- **`DatabaseMigrationIncomplete`.** A concurrent run hit an already-exists error and migrations are still pending. Restart the node. If it repeats, a person has to look at the database, since a duplicate object is in the way.
- **A startup step reports exhausted retries.** The node could not reach its siblings through five attempts. Check that ports 11111 and 30000 are reachable between nodes, and that no other node is mid-restart.
- **A startup step keeps waiting for a busy silo, or gives up waiting.** The node or an active sibling did not answer within the response timeout. Usually it is draining a backlog, and the wait is expected. If the wait escalates to errors and does not end, look for a grain that never answers, such as a deadlock or storage that hangs.
- **A startup step reports an incompatible release, or fails with `Unable to resolve type alias`.** The old and new versions cannot share a cluster. See [Check that the two versions can share a cluster](#check-that-the-two-versions-can-share-a-cluster).

If a new version cannot run against the migrated schema, restore the backup from step 1 and start the previous version. Chronicle does not downgrade a schema.

## Before replacing the next node

Replace the next node only after the one before it has shown that it carries load again. A node that reports ready has not necessarily done that.

### Prerequisites still on hold

Until a connection hand-over capability ships, do not configure a maximum connection age, a forced rebalance or an overload-triggered withdrawal. Old clients take the full registration path after a node is replaced, so the replacement receives every registration at once.

### Readiness policy

Overload alone reports `Degraded` with HTTP 200 on readiness, so the kernel never takes itself out of rotation for it; see [Health endpoints](configuration/health-endpoint.md#kernel-overload). The deployment, not the kernel, decides to pause a planned replacement. The kernel does not poll its peers. Stopping, failed startup and infrastructure failure always take precedence and report 503.

### Stop condition

Do not replace the next silo until all of the following hold for the replacement:

- It serves.
- Its client registrations are applied.
- Its heap has recovered.
- A known marker event has been processed within the deadline you declared for the roll.

Ready alone is not enough.

### Hold path

If the replacement misses its readiness deadline, never touch the surviving node. A kernel held out of rotation is still a cluster member and keeps its observers, so record it separately from a silo that died.

### Abort path

Keep the survivor. Restore the known-good template or image before changing the partition, and verify that the replacement is recreated from it. Do not silence out-of-memory or silo-down alerts during a roll.

Run the first real roll only after both the hold path and the abort path have passed a rehearsal.

## Run without database creation rights

Set `Cratis__Chronicle__Storage__CreateIfMissing=false` when a platform provisions databases and schemas. A missing database fails with `DatabaseDoesNotExist` and a missing schema with `SchemaDoesNotExist`, each naming what to create.

This option stops Chronicle creating databases and schemas only. **Migrations still run in the existing databases**, so the identity Chronicle migrates as still needs rights to create and alter tables in its schema. The `Schema` and `Runtime` identities from [connection resolution](configuration/storage-connection-resolution.md#what-chronicle-asks) can be different logins. You can apply versioned migrations ahead of time with a separate [`--migrate-only` step](configuration/sql-schema-operations.md#provision-before-starting-replicas) that uses the `Schema` identity. The kernel still creates dynamic tables when they are first used, even in Verify mode: event-sequence tables for new sequences, unique-constraint tables and read-model tables, including those created when a projection is rebuilt. So the runtime identity still needs rights to create those tables, and you cannot run the kernel with only `db_datareader` and `db_datawriter` on its own tables.

Each new event store and each new namespace needs a database or schema provisioned ahead of its first use. Without it, the first access fails, and that access can happen after the rollout has finished.

## What Chronicle does not provide

Orleans reactivates the grains of a stopped node on remaining nodes, but Chronicle does not guarantee how long that takes or what clients see meanwhile. Test the rollout against a copy of your data before relying on its availability. Readiness checks startup completion and configured storage checks, not every event store and namespace database, so continue monitoring processing after each node joins.

Mixed versions need compatible grain calls. Follow the [source-release requirements](#supported-source-releases) and check for release-specific exceptions; a new major requires every node stopped first. Do not rely on moving a grain back to an old node that lacks what the new version added. To roll back, stop every node before starting the previous version, and restore the database backup if its schema is no longer compatible.

Do not start an older version once all nodes run the new one, not even a single node. Some releases begin writing a newer storage format as soon as every node supports it, and an older version cannot read what was written that way. Chronicle does not always stop such a node from joining, so update the image version everywhere it is configured, including autoscaling templates. Before going back to an older version, check the rollback notes for the releases in between. If the newer format has been written, the older version needs the backup from before the upgrade, and events appended after that backup are lost.

A separate [`--migrate-only` step](configuration/sql-schema-operations.md) applies versioned migrations, but nodes still create dynamic tables on first use, including in Verify mode. Chronicle neither limits migrations to the newest node nor enforces an expand-then-contract sequence, where additive changes precede removal of old structures. Removing or renaming a column can break nodes still running the old version. Keep overlapping releases additive, or stop the cluster for the change. Chronicle does not downgrade schemas; recovery requires a backup.

## See also

- [Run Chronicle on Azure with Microsoft Entra ID](azure.md)
- [Clustering](configuration/clustering.md)
- [Health endpoint](configuration/health-endpoint.md)
- [Storage connection resolution](configuration/storage-connection-resolution.md)
- [Production deployment](production.md)
