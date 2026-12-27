---
title: Configure read models in Cratis Chronicle Server
description: Configure Cratis Chronicle Server read model replay retention and write batch sizes, and understand retention behavior and generation limits.
---
Read model configuration controls how many revert containers Chronicle keeps after a read model is replayed, the batch size read-model writes are split at, and the page size for bounded snapshot queries. This page describes what Chronicle does today, including what it does not do.

## Example configuration

```json
{
  "readModels": {
    "replayedVersionsToKeep": 1,
    "maxBatchSize": 500,
    "maxSnapshotsPerPage": 100,
    "guardSinkWritesOnWatermark": true
  }
}
```

| Property | Type | Default | Description |
| --- | --- | --- | --- |
| replayedVersionsToKeep | number | 1 | Number of replay occurrences to keep per read model. `snapshotsToKeep` is an alias that sets the same value. |
| maxBatchSize | number | 500 | Maximum number of items per read-model batch. Must be greater than zero |
| maxSnapshotsPerPage | number | 100 | Maximum snapshot limit and default page size for bounded snapshot requests. Must be greater than zero. Requests without bounds are unaffected. |
| rollbackWindow | timespan | `1.00:00:00` | How long retired generations keep following for rollback; applies only with `features.projectionGenerations` enabled |
| maxFollowingRetiredGenerations | number | 1 | Maximum retired generations that keep following; applies only with `features.projectionGenerations` enabled |
| guardSinkWritesOnWatermark | boolean | true | Makes a read model write conditional on the incoming event advancing the read model's last handled event sequence number, so a re-delivered event after a crash is a no-op instead of being folded in twice. Chronicle requests the guard for read models keyed by event source id. A projection that collapses several event sources onto one document (a constant key or a key read from event content) and holds only root property mappings, such as counters, is written exactly once instead: Chronicle records the last event applied for each partition in the `__cratis_sink_applied` collection, in the same transaction as the document, so a redelivered event or a retried failed partition is neither counted twice nor lost. The in-memory sink does the same under one lock. That needs a MongoDB replica set or mongos; on a standalone server the write is unguarded and the kernel logs a warning. The SQL sink keeps them in the `chronicle_sink_applied_positions` table of the read-model database, in the same transaction as the row. It is created on first use, and when the schema mode is Verify it has to be provisioned with the schema command first: without it the SQL sink cannot write exactly once, the projection is written unguarded and the kernel logs an error naming the projection. A collapsing projection with joins, children or removals is not guarded. Set it to `false` only to restore the behavior of earlier versions. See [Step checkpoints](job-throttling.md#step-checkpoints) |

There is no age-based setting. Chronicle counts occurrences; it does not look at how old they are.

## What a revert container is

A replay builds the new read model in a temporary `replay-<container>` container. When the replay completes, Chronicle promotes it to the real container and renames the previous one to a revert container. The container is a MongoDB collection or a SQL table, depending on the sink.

A revert container is named `<container>-<yyyyMMddHHmmss>-<guid8>`, where the timestamp is when the replay started. Chronicle records each replay that left a revert container as an occurrence in the namespace: the `replayed-read-models` collection on MongoDB, or the `ReplayedReadModels` table on SQL. A replay that also ended with failed partitions is recorded too, because the rebuilt container is promoted either way.

An empty replay creates no revert container and is not recorded, and neither is a replay of a graph read model, which is rebuilt in place. When several servers take part in a replay, only the revert container that was created is recorded. A sink that cannot tell whether a container exists, such as the in-memory sink, has every completed replay recorded.

When the sink is PostgreSQL, whichever store the kernel uses, identifiers are limited to 63 bytes. A longer `replay-<container>` or revert container name is stored there as a shortened prefix, `_` and a digest of the full name. Names in other sinks are not shortened. See [long container names on PostgreSQL](../rolling-deploy.md#long-container-names-on-postgresql) before upgrading or rolling back. Known limit: reading such a revert container as an occurrence returns no instances, although the table keeps them.

## Replay retention behavior

Retention is counted per event store, namespace and read model. It keeps the newest `replayedVersionsToKeep` occurrences, ordered by when the replay started, and deletes the revert container of every older one, followed by its occurrence record. Earlier versions also recorded replays that left no revert container. Those records do not count, and are removed the next time a replay starts with more than `replayedVersionsToKeep` occurrences recorded.

Chronicle applies retention at the start of the next replay of that read model, before it creates the new replay context. The occurrence for a replay is recorded when that replay ends. As a result, up to `replayedVersionsToKeep` + 1 tracked revert containers exist between replays:

- `0` removes every previous occurrence when the next replay starts, so one revert container exists after a replay.
- `1` (default) keeps the previous occurrence while the next replay runs. Once that replay ends there are two revert containers, and the older one is deleted when the replay after that starts.
- A higher number keeps more history for diagnostics or rollback workflows, at the cost of storage.

Read models owned by the Chronicle kernel itself apply `0` at the start of a replay and again after promotion, so they keep no revert container once a replay has finished.

Apart from that extra pass for kernel-owned read models, retention runs only at the start of a replay. There is no pass at startup, on a schedule or based on age. A revert container for a read model that is never replayed again stays where it is.

The `rollbackWindow` and `maxFollowingRetiredGenerations` settings belong to [projection generations](features.md), which are off by default and remain experimental: rebuilds still use legacy replay. They are separate and do not change this retention. For example, `Cratis__Chronicle__ReadModels__RollbackWindow=02:00:00` and `Cratis__Chronicle__ReadModels__MaxFollowingRetiredGenerations=2` override the generation policy defaults; they do not enable generation rebuilds.

## What Chronicle never removes

These are not cleaned up automatically today:

- **Revert containers without an occurrence record.** If a server stops while it promotes a replay and another server finishes the promotion later, the previous container is renamed but not recorded. Versions of Chronicle that did not record replays ending with failed partitions left such containers too. Nothing knows about them, so check for leftovers as described below.
- **A leftover `replay-<container>` container.** Chronicle does not report or delete it. Only the next replay of the same read model clears it, and Chronicle refuses to delete it as a revert container.

## Checking for leftovers

To see what Chronicle tracks, open the Read Models page in the Workbench. The occurrence selector lists the tracked occurrences with their date and generation, and lets you browse each one. The CLI lists the same occurrences, including the container and revert container names:

```shell
cratis chronicle read-models occurrences <READ_MODEL_TYPE>
```

On MongoDB, you can find containers Chronicle does not track by comparing the collection names in the database with the `containerName` and `revertContainerName` values in the `replayed-read-models` collection. A collection named like a revert container but missing from that collection is untracked. On SQL, the occurrences are in the `ReplayedReadModels` table, but some databases shorten long table names, so a physical table name may not match the recorded name exactly. Check such tables by hand rather than by exact name. Do not delete a `replay-<container>` container while its read model is replaying.

Chronicle makes no promise about how long a revert container exists. Do not rely on it for data retention or legal requirements.

## Fenced sink writes

With `Features.ProjectionGenerations` enabled, each MongoDB sink transaction covers at most `maxBatchSize` documents. A bulk flush larger than that is split into several transactions whose writes are idempotent, so a retry of a part is safe.

A single changeset that touches more documents than `maxBatchSize` and contains a non-idempotent operation, for example a child addition (`$push`), cannot be split safely and is refused. Chronicle raises `OversizedChangesetCannotBeSplit`, logs an error naming the read model, key, partition, collection, the blocking operations and `maxBatchSize`, and the partition fails.

To resolve it:

1. Raise `maxBatchSize` (`Cratis__Chronicle__ReadModels__MaxBatchSize`) above the number of documents the changeset touches. Larger transactions run longer, and MongoDB aborts a transaction that exceeds `transactionLifetimeLimitSeconds` (default 60).
2. Retry the failed partition.
