<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/upgrade-and-recovery.md -->
# Upgrade, back up and recover a kernel

## Contents

- Choose the upgrade shape
- Cross major versions
- Roll out a multi-node upgrade
- When a new node does not come up
- Back up and restore
- System event store
- What is not guaranteed

## Choose the upgrade shape

| Situation | How to upgrade |
| --- | --- |
| Single node | Back up, stop the node, start the new image against the same storage, wait for readiness |
| Multi-node, and you have confirmed the running and target releases can share a cluster | Replace nodes one at a time |
| Multi-node, any other case: a new major, a stop-start release in range, compatibility not confirmed, turning cluster TLS on or off, or changing `clustering.distributedGrainDirectoryEnabled` | Stop every node, then start the new version |

During a rolling replace, old and new nodes form one cluster and call each
other's internal grain contracts. A minor or patch release may change those
contracts; its release notes then carry the sentence `Requires a stop-start
deploy: this release cannot share a cluster with <previous release>.` Search
the notes of every release after the running one, up to the target, for
`requires a stop-start deploy`. If any matches, or you cannot confirm, stop
every node: stopping first is always safe, only the overlap fails. Such a
release keeps the client contract and stored data compatible, so clients and
storage need nothing special. In Kubernetes, scale to zero and back or use the
`Recreate` strategy for that upgrade; in Azure Container Apps, use single
revision mode with no overlap.

Search the same notes for replay steps. For example, crossing into the release
that carries joined-event positions through a replay: if a node on the old
version completes a replay during a rolling replace, those positions are lost.
Once every node runs the new version, replay the affected SQL projections with
joins in full.

The `cratis` CLI's `check-release` is not this check: it tells whether a
*client* release fits a running kernel (kernel version, client contracts,
event type registrations), not whether two kernel versions can share a
cluster.

Always take a restorable backup first. A starting node may migrate the storage
schema, and there is no schema downgrade: the only way back is a restore.
Reverting the image does not undo storage writes.

## Cross major versions

Skipping majors is allowed, but the work is every boundary in between, so
read each major's upgrade notes in order before starting. Compile-time changes
accumulate and are fixed once against the target. Stored-state changes are
ordered and still apply when skipped: 6 → 7 (observer keys), 10 → 11 (job
state) and 13 → 14 (read-model and event-type layout). Across any of them,
take a backup you have restored from at least once, and rehearse the whole
path on a copy of production data, not on an empty database.

- Crossing 10 → 11 leaves in-flight job state unreliable. Let jobs whose
  completion matters finish first.
- A major can break the .NET client's binary interface while changing
  nothing on the wire or in storage. Rebuild every .NET assembly that
  references the client against the target release, even when its source
  compiles unchanged. The rebuild can be the first time Chronicle's code
  analysis rules run in the build; fix what they report.
- A major can change the cluster so that the target cannot share a cluster
  with the running release. Then stop every node and start them all on the
  target together; never roll nodes one at a time across such a boundary.
  Clients, their wire contract and stored data are unaffected by that alone.
- Crossing 15 → 16 moves everything onto one port. The separate management
  port (8080 by default) is gone: gRPC, the Workbench, the REST API, sign-in
  and health are all on 35000, over TLS, so the Workbench is at
  `https://<host>:35000`. Before starting the target:
  - remove `managementPort` from the kernel configuration, `ManagementPort`
    from client options, and the `workbench.tls` block (the top-level `tls`
    certificate now serves the Workbench too);
  - in an Aspire app host, replace `DefaultManagementPort` and the
    `management` endpoint with the single `grpc` endpoint;
  - repoint port mappings, ingress rules, probes and bookmarks from the
    management port to 35000 and from `http` to `https`;
  - give a production kernel a certificate. Only a development image
    generates its own. Listeners, certificates and probes on the target are
    in [network and TLS](network-and-tls.md).
- Compatibility runs one way and only within a major: the release gate checks
  each kernel's wire contract against the first stable release of every
  earlier minor of its major. It compares contracts; it does not run old
  clients. A newer client against an older kernel is not checked, so upgrade
  the kernel first or with its clients. Excluded releases are not covered. Across a major there is no
  guarantee: upgrade the kernel and its clients together. The TypeScript client has its own version
  line, so test it against the kernel version you run.

## Roll out a multi-node upgrade

1. Confirm the releases can share a cluster (above); otherwise stop every node
   instead of rolling.
2. Back up the storage and confirm the encryption certificates are in the
   backup set. Read the release notes for schema changes: removing or renaming
   a column or tightening a constraint breaks nodes still on the old version,
   so keep overlapping releases additive or stop the cluster.
3. If schema changes must not run from serving nodes, run the schema job first
   (see [storage](storage.md)) and block the rollout unless it succeeds.
4. Upgrade **one** node. Wait for `/health/ready` and check its log before
   touching the next.
5. Replace the remaining nodes one at a time, waiting for readiness each time.
   Keep the mixed window short; never leave a cluster mixed overnight.
6. Use `/health/live` (or a TCP check on the kernel port) for startup and
   liveness probes and `/health/ready` only for traffic gating. A node waiting
   on a schema lock is alive but not ready; restarting it does not help.
7. Give each container a stop grace period of at least 30 seconds so it leaves
   the cluster cleanly.
8. Keep `authentication.enforceAdministratorPolicyForOperations` unchanged
   until every node runs the new version, then change it on all nodes together.
9. Afterwards, gate on the application's observers, not on kernel readiness:
   readiness does not mean observers have caught up. The `cratis` CLI's
   `diagnose` command with required observers is the check
   (`cratis-chronicle-cli-operations` skill). If an old node completed a replay
   of a joined SQL projection during the mixed window, the positions of its
   joined events are missing: replay that projection in full.

When several nodes start together, one applies the schema changes and the
others wait for it, up to five minutes. Event store and namespace databases are
migrated on first access, while the cluster is serving.

## When a new node does not come up

| Symptom in the log | Meaning | Action |
| --- | --- | --- |
| `DatabaseSchemaLockNotAcquired` | Another node held the schema lock for more than five minutes | Find the migration still running or the node that crashed holding it; let the waiting node restart. Start no further nodes meanwhile |
| `DatabaseMigrationIncomplete` | An object already exists but migrations are still pending | Restart once. If it repeats, repair the schema from a backup and verified evidence; do not delete migration history |
| A startup step reports exhausted retries | The node could not reach its siblings | Check the silo and gateway ports between nodes and that no other node is restarting |
| A startup step reports an incompatible release, or `Unable to resolve type alias` | Old and new versions cannot share a cluster | Roll the new node back, stop every node, then start the new version |
| Live but never ready on a single node | Another kernel holds the single-writer lease on the same storage | Stop the other kernel; do not run two single-node kernels on one store. If the platform starts the replacement before stopping the old instance, enable lease standby ([Start-before-stop rollouts](configuration.md#start-before-stop-rollouts-of-a-single-node)) |

## Back up and restore

A database backup alone is not restorable. Back up, and restore **in this
order**:

1. The encryption certificates and their passwords, exactly the ring that was
   configured when the backup was taken. The current ring may no longer hold
   them: put retired certificates back under `previous` before the first start,
   because a database backup carries no private keys. Keep a retired
   certificate for as long as any backup needs it.
2. The storage database. It carries the events, observer state, the protected
   key ring, webhook credentials, users and applications.
3. A separate compliance key store, if one is configured. The encryption
   certificate does not protect these keys. Restore it to the same point in
   time as the database; a newer key store is not a substitute. If it ends up
   older, personal values of subjects created since read as empty, and
   erasures made since are silently undone: re-apply every confirmed erasure
   before admitting traffic, and never reintroduce deleted keys.

Restore into isolation, start **one** node without traffic, check readiness
and read `GET /diagnostics/encryption-certificates`. If `retiredCertificatesInUse` is
`true` (keys reported `Retired`), add the missing certificate under `previous`
and restart before starting the other nodes or admitting traffic. Test
the restore before you need it. Read models can be rebuilt by replay; events,
keys and certificates cannot.

## System event store

The kernel keeps its own state (users, applications, definitions) in a System
event store. Only administrators can read or operate on it, and nothing can
register projections, reactors or reducers for it. Its observers are registered
by the kernel at every start, which also lifts an observer-level quarantine on
them; a restart is therefore the first recovery step for a quarantined System
observer. A quarantined partition of a System observer still needs an
administrator to release it. With an external authority there is no
administrator, so those operations are unavailable.

## What is not guaranteed

- No zero-downtime promise for a rollout; test it against a copy of the data.
- No rollback while versions are mixed; roll back by stopping every node.
- No schema downgrade; restore from backup.
- Readiness covers startup and storage, not cluster membership or observer
  progress.
