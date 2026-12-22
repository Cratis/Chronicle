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
     because another silo can promote a replay in the meantime. A sink that cannot obtain it fails with a clear error.
3. **Positions live and die with their destination.** Promoting a replay makes its positions the live ones. Abandoning a replay,
   clearing a destination or removing it affects that destination only.
4. **Existing positions are migrated to the live destination only.** A branch or a rehearsal starts without positions.
5. **When it is not certain that an existing position describes the live documents, it is discarded.** A missing position can let a
   redelivered event be applied twice; a wrong one hides an event for good. That applies to positions stored while a replay was
   open, which earlier versions recorded under the same key. For the same reason a migrated position never replaces one already
   recorded for the destination, and rebuilding the live destination also deletes what is left in the old format, so that it cannot
   be migrated into the rebuilt documents afterwards.
6. **Every provider runs the same specifications**: two destinations with the same sequence numbers, a rebuild of one of them, an
   abandoned replay and a promoted one.

## Consequences

- The stored format changes, and only forward. SQL reuses the existing columns, so its schema does not change. MongoDB adds rows
  in a new format to the same collection.
- **During a rolling upgrade, kernels of both versions run side by side and do not see each other's positions.** After a rollback,
  the older kernel does not see the migrated ones either. An event that is redelivered across that boundary can be applied twice,
  which leaves an accumulated value too high until the read model is rebuilt. No event is lost. Stopping every old kernel before
  the new ones start avoids the overlap.
- Upgrading while a replay is open is not recommended: its positions are discarded, so an event redelivered to it can be applied twice.
- MongoDB makes one extra metadata lookup for each exactly-once write, and needs the `listCollections` privilege.
- The change is delivered in three steps: the contract with the in-memory sink, then SQL, then MongoDB. Until its step is delivered,
  a provider keeps its positions by read model, as before.

## Alternatives considered

- **Keep the read model as the key and clear the positions when a replay begins or a read model is removed.** This is what exists
  today. It cannot separate destinations that are written during the same period.
- **A generation number for each read model, switched when a replay is promoted.** On MongoDB the switch cannot be atomic with the
  rename, so a crash in between leaves the live documents with the wrong positions.
- **A marker document inside the collection.** It would show up in queries, in counts and in the check for an empty replay.
- **A new SQL table or primary key.** It needs a schema change for something the existing columns can hold.
