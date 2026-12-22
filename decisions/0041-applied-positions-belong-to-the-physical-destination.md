---
id: 0041-applied-positions-belong-to-the-physical-destination
title: Keep the positions of exactly-once writes for each physical destination, not for each read model
status: proposed
stage: none
class: architecture
reversibility: costly
proposed: 2026-12-22
applies-to:
  - Source/Kernel/Storage/Sinks/IAppliedPositions.cs
  - Source/Kernel/Storage/Sinks/ExactlyOnceApplication.cs
  - Source/Kernel/Storage.InMemory/Sinks/**
  - Source/Kernel/Storage.MongoDB/Sinks/**
  - Source/Kernel/Storage.Sql/Sinks/**
  - Source/Kernel/Storage.Specs/Sinks/for_ISink/**
---

<!-- markdownlint-disable-next-line MD025 -->
# Keep the positions of exactly-once writes for each physical destination, not for each read model

Proposed on 2026-12-22. It is accepted when the pull request that introduces it is approved.

## Context

A projection that collapses several event sources onto one document writes exactly once: next to the documents, the sink keeps the
last event sequence number it applied for each partition, and skips an event at or below it. MongoDB and SQL key those positions
by read model identifier.

One read model can have several physical destinations at the same time: the live container, the container a replay builds, and the
container of a branch or a rehearsal. They receive the same events with the same sequence numbers. When they share positions:

- an event applied to one destination is skipped in another that never received it, and is missing there until a rebuild;
- rebuilding or removing one destination forgets what was applied to the others, so a redelivered event is applied to them twice;
- a replay that is abandoned leaves positions that describe documents nobody reads.

## Decision

1. **A position belongs to the physical destination the document was written to**: one table or one collection.
   `IAppliedPositions` is bound to one destination and to one transaction or lock, and takes only the partition.
2. **The provider decides what identifies a destination.** The shared contract carries no provider's notion of identity.
   - In memory, positions are held beside the documents of each sink, live and replay apart.
   - In SQL, it is the event store, namespace, read model and table. Table renames are transactional, so promotion moves the
     positions in the transaction that renames the tables.
   - In MongoDB, it is the UUID of the collection. A rename cannot take part in a transaction, but it keeps the UUID, so the
     positions follow the documents without a second step. The UUID is looked up for every write and never kept between writes,
     because another silo can promote a replay in the meantime. The write starts its snapshot transaction with a read before the
     lookup, and a retry starts again from there, so a promotion after the snapshot makes the write fail and retry instead of
     landing in another collection than its position. A sink that cannot obtain the UUID fails with a clear error.
3. **Positions live and die with their destination.** Promoting a replay makes its positions the live ones. Abandoning a replay,
   clearing a destination or removing it affects that destination only.
4. **Existing positions are not migrated.** They are stored under the read model identifier only, so a position that a branch, a
   rehearsal or an abandoned replay wrote cannot be told apart from one that belongs to the live documents.
   Every provider ignores them. The last handled event stored on a document does not prove an old position either: a document
   copied to a branch or a rehearsal is stamped with the event before the one that caused the copy, whether or not it holds it.
5. **A missing position is preferred over a wrong one.** A missing position can let a redelivered event be applied twice; a wrong one
   hides an event until the next rebuild. Therefore:
   - when it is not known which destination a position belongs to, it does not count;
   - rebuilding a destination deletes its positions before its documents, or in the same transaction, so that a crash in between
     leaves too few positions and never too many. Replacing the live documents, by a rebuild or a promoted replay, also deletes
     what is left in the old format.
6. **The previous release can clear the new positions.** It rebuilds a read model by deleting every position stored under the read
   model identifier. The new format stays reachable by that deletion: MongoDB keeps the read model field, and SQL keeps the read
   model in the column that is deleted by and puts the destination in the partition key. Otherwise a rollback, a rebuild and a new
   upgrade would bring back positions that hide events from the rebuilt documents.
7. **Every provider runs the same specifications**: two destinations with the same sequence numbers, a rebuild of one of them, an
   abandoned replay and a promoted one.

## Consequences

- The stored format changes, and only forward. SQL reuses the existing columns, so its schema does not change. MongoDB adds rows
  in a new format to the same collection. The previous release still starts and works on the same database after a rollback.
- **Kernels of the two versions do not see each other's positions.** An event redelivered across an upgrade, a rollback or a
  period where both versions run can be applied twice, which leaves an accumulated value too high until the read model is rebuilt.
- **The release that contains the SQL step requires a stop-start deploy**, with the marker from
  [decision 0037](./0037-kernel-grain-contracts-may-change-in-a-minor-with-a-stop-start-deploy.md). The previous release renames the
  tables when it promotes a replay, but does not move the new positions. A replay that the new version began and the old version
  promoted would leave positions that hide events from the promoted table. MongoDB does not have this problem, because the UUID
  moves with the collection.
- **Do not upgrade while a replay is open.** The positions the replay stored in the old format are ignored, so an event redelivered
  to it can be applied twice.
- **Before a rollback, finish the open replays.** A replay that is still open must be started again on the previous release, not
  resumed. If it was resumed and promoted there, rebuild that read model after the next upgrade.
- **A rebuild that is interrupted on the previous release can hide events later.** That release deletes the documents before the
  positions. If it stops between the two, positions in the new format remain without their documents. The previous release ignores
  them, but the next upgrade does not, and then skips redelivered events up to those positions. Complete the rebuild before
  upgrading again, or rebuild the read model after the upgrade.
- An upgrade does not repair documents. If an abandoned replay on an earlier version hid an event from the live documents, only a
  rebuild brings it back.
- MongoDB makes one extra metadata lookup for each exactly-once write, and needs the `listCollections` privilege.
- The change is delivered in three steps: the contract with the in-memory sink, then SQL, then MongoDB. Until its step is delivered,
  a provider keeps its positions by read model, as before.

PostgreSQL truncates identifiers to 63 bytes, so long replay and backup names could address one table. There, and only there,
a name that does not fit is a truncated prefix and a digest of the full name; SQL Server and SQLite keep the full name, so their
open replays stay resumable. A shortened replay table that does not exist is neither resumed nor promoted. Backups an earlier
release left under a truncated name keep being rescued as before, and are never taken over by a new backup.

## Alternatives considered

- **Keep the read model as the key and clear the positions when a replay begins or a read model is removed.** This is what exists
  today. It cannot separate destinations that are written during the same period.
- **A generation number for each read model, switched when a replay is promoted.** On MongoDB the switch cannot be atomic with the
  rename, so a crash in between leaves the live documents with the wrong positions.
- **A marker document inside the collection.** It would show up in queries, in counts and in the check for an empty replay.
- **Copy the existing positions to the live destination.** It would keep more redelivered events from being applied twice after the
  upgrade, but it can carry over the position of a branch, and that hides an event from the live documents.
- **A new SQL table or primary key.** It needs a schema change for something the existing columns can hold.
