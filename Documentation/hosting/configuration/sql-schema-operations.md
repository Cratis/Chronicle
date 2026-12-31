---
title: Provision and verify Cratis Chronicle SQL schemas
description: Apply Chronicle SQL migrations before rolling out replicas, then verify schema readiness without joining the cluster or changing the database.
---
Run Chronicle SQL migrations as a separate deployment step when Kernel replicas must start without applying versioned schema changes. Use `--migrate-only` to provision, `--verify-schema` to check readiness without changing the database, and `SchemaMode=Verify` on the replicas. These operations support PostgreSQL, SQL Server, and SQLite.

Use the same Chronicle Server build and storage placement for the migration job and replicas, while selecting the appropriate schema or runtime identity through [storage connection resolution](storage-connection-resolution.md). Verification prevents versioned migrations at runtime; it does not prohibit all data definition operations (DDL), because dynamically shaped tables can still be created on first use.

For rolling upgrades, SQL Server storage requires a source release of 19.115.1 or later: releases before 19.115 cannot connect through SqlClient, and 19.115.0 is listed as unusable in `.github/rolling-upgrade-unusable-releases.txt` because of the Data Protection key-ring deadlock (#5485). See [Supported source releases](../rolling-deploy.md#supported-source-releases).

## Provision before starting replicas

Run the server executable once with `--migrate-only`:

```sh
./Cratis.Chronicle.Server --migrate-only \
  --event-store orders --namespace production
```

This process does not start Orleans, cluster membership, or HTTP listeners. It uses the configured `schema` connection identity, creates missing databases and schemas only when `Storage.CreateIfMissing` permits it, and applies migrations under Chronicle's per-database schema locks.

The operation discovers the cluster database, the System event store and its Default namespace, and every registered event store and namespace. It includes Default for each store. Repeat `--event-store` to add stores; repeat `--namespace` to add namespaces to each explicitly supplied store.

| Scope | What provisioning prepares |
| --- | --- |
| Cluster and event stores | Versioned cluster and event-store schemas |
| Namespaces and jobs | Namespace and jobs migrations; event-log, system, outbox and shared named-tag tables; existing sequence tables, including inboxes |
| Read-model databases | Database readiness, `chronicle_sink_cycle_receipts` including its `CreatedAt` index, and `chronicle_sink_applied_positions`; not arbitrary read-model tables |

Multi-write SQL sink cycles use the receipt table to commit atomically. If only its `CreatedAt` index is missing, provisioning creates that index.

If the receipt table has drifted unsafely (for example a changed column or primary key), `--migrate-only` refuses to provision it and does not repair it. Fix the table by hand and run the operation again.

Explicit stores and namespaces are registered so subsequent kernel boots can discover them. Re-running the operation is supported. Applied migration identifiers unknown to the current build are reported but do not cause verification to fail.

For containers, set `Cratis__Chronicle__Storage__SchemaAction=MigrateAndExit` instead of passing `--migrate-only`. The command-line action takes precedence over the configured action.

## Verify readiness

Run a read-only schema probe:

```sh
./Cratis.Chronicle.Server --verify-schema \
  --event-store orders --namespace production
```

For a container, set `Cratis__Chronicle__Storage__SchemaAction=VerifyAndExit` instead. Verification reads migration history and table metadata. It does not register stores, acquire schema migration locks, create databases or schemas, or apply migrations.

The check covers versioned Entity Framework (EF) schemas, well-known sequence tables, the `chronicle_sink_cycle_receipts` table with its `CreatedAt` index, and the `chronicle_sink_applied_positions` table. It does not check future dynamically shaped read-model or constraint tables. A missing or drifted receipt table, or a missing applied-positions table, fails with `SchemaNotCurrent`; verification does not create or repair it.

Require exit code `0` from the migration job and readiness probe before rolling out replicas. Then configure normal replicas with:

```sh
export Cratis__Chronicle__Storage__SchemaMode=Verify
./Cratis.Chronicle.Server
```

`SchemaMode` defaults to `Migrate`, which applies migrations on access. `Verify` disables database and schema creation regardless of `CreateIfMissing`. Before accepting traffic, startup checks the cluster, System event-store, Default namespace and jobs schemas. Later versioned-schema accesses also fail if migrations are pending, including jobs initialization. Dynamically shaped tables still use their existing per-table creation path; see [Runtime permissions and receipt readiness](#runtime-permissions-and-receipt-readiness) before restricting the runtime identity.

Do not set `SchemaAction` on normal replicas: any non-`None` action exits instead of running the server. MongoDB supports these actions for [index provisioning and verification](mongodb-index-operations.md); its startup `Verify` check only warns and does not fail startup. InMemory schema actions remain successful no-ops, and normal startup warns when `SchemaMode=Verify` is configured for InMemory.

## Exit codes

| Code | Meaning |
| --- | --- |
| `0` | Migration completed, verification is current, or storage has no versioned schema. |
| `2` | Verification found a missing database, schema, required table or pending migration. |
| `3` | A database schema lock could not be acquired before its timeout, including the SQLite migration lock. |
| `4` | Configuration is invalid, or migration needs a database that creation policy does not permit Chronicle to create. |
| `1` | An unexpected error occurred, or the action was stopped before it completed. |

Ctrl+C, `SIGTERM` (for example `docker stop` or a Kubernetes pod stop) and `SIGQUIT` cancel a running action. It logs that it was cancelled and exits with code `1`; run it again to finish. An interrupted PostgreSQL index build is repaired on the next run.

Structured logs identify the logical scope, database, pending migrations, elapsed time and final exit code. Correct the reported configuration or run the migration job before retrying; do not treat a timeout as success.

## Kubernetes deployment

Use a Job ahead of the replica rollout. The referenced secrets must contain the appropriate `Cratis__Chronicle__Storage__*` environment variables. Use the same pinned server image for both resources; the image below illustrates the configuration.

```yaml
apiVersion: batch/v1
kind: Job
metadata:
  name: chronicle-migrate
spec:
  backoffLimit: 0
  template:
    spec:
      restartPolicy: Never
      containers:
        - name: migrate
          image: cratis/chronicle:latest
          args: ["--migrate-only", "--event-store", "orders", "--namespace", "production"]
          envFrom:
            - secretRef:
                name: chronicle-schema-storage
```

Wait for this Job to complete successfully before rolling out replicas. A failed or timed-out Job must block the rollout. Each server container then uses the runtime storage configuration and Verify policy:

```yaml
envFrom:
  - secretRef:
      name: chronicle-runtime-storage
env:
  - name: Cratis__Chronicle__Storage__SchemaMode
    value: Verify
  - name: Cratis__Chronicle__Storage__SchemaAction
    value: None
```

## Runtime permissions and receipt readiness

The runtime identity still needs permissions for Chronicle's dynamic per-table operations. In Verify mode, these tables are still created when first used:

- Event-sequence tables for sequences that did not exist when `--migrate-only` ran.
- Unique-constraint tables.
- Read-model tables, including the per-generation tables created when a projection is rebuilt.

Per-sequence upgrades add nullable `OriginalContent` and `Revisions` columns in both Migrate and Verify modes. SQL storage keeps the existing content columns current so earlier nodes still read revised content. Originals already overwritten by a revision before this release are lost and are not backfilled; such events report no original content. Revisions made by earlier nodes are served but are not recorded in history. A redaction by an earlier node can leave history in those columns: new readers ignore it immediately, and the next new-node table initialization clears it from redacted rows. SQL content verification remains unavailable.

The `chronicle_sink_cycle_receipts` and `chronicle_sink_applied_positions` tables are different: Verify mode does not create them. Run `--migrate-only` first, including after an upgrade. A Verify replica fails at startup with `SchemaNotCurrent` if the receipt table or its required index is missing or drifted, or the applied-positions table is missing, in any known event store and namespace, including the system store and default namespaces. It does not report ready or repair the table.

`--verify-schema` checks the same receipt schema. Multi-write cycles also fail with `SchemaNotCurrent` if the receipt schema is missing or drifted when accessed at runtime.

Two upgrade rules follow from this:

- Drop the `chronicle_sink_cycle_receipts` table only while no silo running the new version is using the database. A running silo can lose a cycle's receipt, which it needs to tell whether a retried cycle already committed.
- A namespace created after `--migrate-only` ran has no receipt table. Run `--migrate-only` again for it (`--event-store` and `--namespace`) before Verify replicas serve its multi-write cycles.

### Receipt cost and retry budget

Every multi-write cycle whose execution strategy has `RetriesOnFailure` enabled inserts a receipt on its **first attempt**, even if no retry occurs. The first attempt skips the receipt probe but pays for the receipt write, its index maintenance and amortized cleanup. Subsequent attempts probe before reapplying writes. SQLite's default strategy does not retry and writes no receipts; it still needs the receipt schema in Verify mode.

The five-minute limit is the verification window for retries within one call, measured on the database clock, not the receipt's storage lifetime. Keep the total execution-strategy retry budget, including command execution and delays, within that window.

When a retry finds no receipt after the window, it throws `SinkCycleOutcomeUnknown` rather than applying the cycle again. The Error log identifies the read model, sequence number and receipt id: the outcome is unknown and too old to verify. Investigate the committed read-model state and decide on a replay instead of blindly retrying the write.

Receipts do not deduplicate redelivery. A redelivered cycle starts a new call with a new receipt id and can apply the writes again, even if the previous call's receipt remains. Expired or deleted receipts cannot establish that an earlier delivery committed, and a new call does not emit the old call's outcome-unknown Error merely because it was redelivered.

Finished receipts are cleaned up in batches; receipts left by crashed owners are swept after 24 hours. That retention period is not a redelivery or exactly-once guarantee.

## Runtime SQL timings

These settings under `sql` tune SQL storage at runtime.

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| sql.liveQueryPollIntervalSeconds | number | 2 | Seconds between polls of the database for live, database-watching queries. Chronicle polls and re-emits only when the result changes. A larger value lowers database load and delays updates. Live queries that [listen for changes](#push-live-queries-on-postgresql) poll on `sql.liveQueryPushPollIntervalSeconds` instead |
| sql.liveQueryPush | boolean | false | Wake live queries when the database reports a change to the table they read, instead of waiting out the polling interval. PostgreSQL only; other providers keep polling |
| sql.liveQueryPushPollIntervalSeconds | number | 30 | Seconds a live query that listens for changes waits for a signal before it reads anyway, as a safety net for a missed signal |
| sql.liveQueryMinimumIntervalMilliseconds | number | 250 | Shortest time between two reads of a live query that listens for changes. Every signal reads the query again, so this keeps a constantly written table from being read more often than polling would |
| sql.shadowIndexDdlTimeoutSeconds | number | 600 | Timeout for shadow-index CREATE and DROP statements and their reconciliation deadline. Must be positive. Ordinary SQL commands keep their own timeout. Raise it for very large tables |

Example: `Cratis__Chronicle__Sql__LiveQueryPollIntervalSeconds=5`.

### Push live queries on PostgreSQL

Polling reads every observed table once per interval, per observation, however rarely it changes. With `sql.liveQueryPush` enabled on PostgreSQL, Chronicle creates a statement-level trigger on each observed table that sends the table name through `LISTEN`/`NOTIFY`. One listener connection per database serves every live query of that database, and a live query reads again when its table changes. Writes from any source, including manual SQL and restores, are seen.

Things to know before you enable it:

- The trigger is created by the Chronicle database user the first time a table is observed, so it needs the privilege to create triggers. It is not created when `storage.schemaMode` is `Verify`; live queries then poll.
- The listener connects with the connection string of the observed database. A pooler in transaction mode, such as PgBouncer, does not support `LISTEN`, so point Chronicle at the database directly. With Microsoft Entra token authentication, where the password is not in the connection string, or when the listener cannot connect, the live query logs a warning and polls.
- Notifications are lost while the listener is disconnected. When it reconnects every live query reads again, and the safety poll covers anything else.
- The trigger adds a small cost to every write statement. Measure it on write-heavy read models before you enable it for them.
- Replay promotion swaps tables with a rename, which fires no trigger. Chronicle creates the trigger on the promoted table and signals the swap in the promotion transaction.

## Plan schema changes during a rollout

Verification ignores applied migration identifiers unknown to the current build, so that check alone does not establish compatibility with older replicas. Review schema changes for compatibility with every server version that will access the database during the rollout; do not treat a successful readiness probe as proof that mixed versions can run safely.

Keep the migration job and replicas pointed at the same physical databases through [storage connection resolution](storage-connection-resolution.md).
