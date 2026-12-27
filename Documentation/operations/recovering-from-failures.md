---
title: Choose a Chronicle observer recovery
description: Chronicle retry preserves partition state; replay can rebuild a read model. Clear quarantine after fixing the cause and check for repeated side effects.
---

Cratis Chronicle recovers a failed observer partition by retrying from the failure or replaying history. Retry keeps the state already accumulated; replay processes earlier events again. Choose between them based on whether that state is still correct, and check which handlers and external effects will run again. A replay of the whole observer rebuilds its read model. For most reducers, [replaying one partition](#replay-one-partition-of-a-reducer) rebuilds the read model of that partition.

## Failed and quarantined partitions

A failed partition holds back processing for that partition after an event could not be handled. Other partitions can continue. Chronicle retries with exponential backoff, increasing the delay between attempts up to the configured maximum. An observer subscription, such as one following a redeploy, also requests recovery of eligible failed partitions.

Once the retry budget is exhausted, the partition is quarantined and automatic retries stop. `MaxRetryAttempts` defaults to 10; 0 means unlimited retries. Configure the budget and delays in [observer configuration](/chronicle/hosting/configuration/observers/).

The observer itself can also be quarantined when configured failure thresholds are reached. That stops recovery across the observer, not just one partition. Check both levels before assuming that releasing a single partition will get it moving.

## Choose an action

Resolve the cause before restarting processing. A transient dependency failure may need no code change; a handler bug needs a fix and redeployment. If earlier processing wrote incorrect state, retry alone leaves that state in place.

| Situation | Action | Consequence |
|---|---|---|
| The cause is resolved and the existing state is correct | [Retry partition](/cli/chronicle/observers/#retry-partition) | Resumes at the earliest event not known to have been handled, without resetting accumulated state. If a live delivery fails although every event in it was reported as handled, it resumes at the last of those events. Events from the resume position can be delivered again, so a handler can repeat an external effect that completed before the failure. |
| A reactor must handle all of one partition's events again | [Replay partition](/cli/chronicle/observers/#replay-partition) | Processes that partition's history from its first event. |
| The read model of one reducer partition is wrong | [Replay partition](/cli/chronicle/observers/#replay-partition) | Rebuilds the read model of that partition, if [the conditions](#replay-one-partition-of-a-reducer) are met. |
| A projection's read model is wrong, even for one partition, or a logic change requires a rebuild | [Full observer replay](/cli/chronicle/observers/#replay) | Processes history across the observer. The wider scope can repeat work that was already correct. |
| A partition has exhausted its retry budget | [Clear partition quarantine](/cli/chronicle/observers/#clear-partition-quarantine) | Resets its retry budget, keeps attempt history and, by default, starts a retry. It does not repair state. |
| A partition failed because its catch-up or replay stopped and Chronicle has no reliable position to continue from | For a reactor or reducer, [replay the partition](/cli/chronicle/observers/#replay-partition). For a projection, use a [full observer replay](/cli/chronicle/observers/#replay). | Processes the history again, including the events that were missed. For a reactor or reducer, the failure clears only if the replay covered the full partition. For a reducer, the replay must also have rebuilt the read model; otherwise use a full observer replay. For a projection, only a full observer replay clears it. Chronicle refuses to retry it or clear its quarantine, because neither handles the missed events. |
| The observer itself is quarantined | [Clear observer quarantine](/cli/chronicle/observers/#clear-quarantine) | Lets the observer resume, but leaves individually quarantined partitions quarantined. |

For several failed partitions with the same resolved cause, [`retry-failed-partitions`](/cli/chronicle/observers/#retry-failed-partitions) requests recovery together. It requires Chronicle 19.80.0 or later and returns before recovery finishes. Inspect the remaining failures rather than treating the command result as completion.

Every operator command that changes an observer - replay, retry-failed-partitions, retry or replay of one partition, fast forward, and clearing the quarantine of an observer or a partition - is accepted as a job: the command returns at once, even while the observer is busy serving its client, and the job gives the request to the observer when it can. The replay command returns the id of that job; follow it with [`jobs get`](/cli/chronicle/jobs/). The commands that report an outcome (fast forward, retry of a partition, clearing the quarantine of a partition) report `Accepted`; what became of the request, such as an observer that is quarantined or replaying, or a partition that is not failed, is the result of the job and shows there as its failure reason. Repeating a command while its job is unfinished joins the job instead of creating another, also when two identical commands arrive together.

Clearing partition quarantine requires Chronicle 19.29.0 or later. Use `--no-retry` if you want to clear it without requesting an immediate retry. Clearing either level of quarantine does not fix the cause. If both levels are quarantined, release the observer first, then address its partitions.

### Events delivered again after a catch-up stopped

When an observer catch-up stops without finishing, for example because its silo went down, Chronicle can catch up the partitions it was holding from where that catch-up started. Events it had already handled for them can then be delivered again, so a reactor can repeat a side effect.

For a reducer, Chronicle first checks whether the stored read model may already include events from after that start. If so, it replays the partition instead, which rebuilds the read model. If [the conditions](#replay-one-partition-of-a-reducer) for that are not met, it logs a warning and continues the catch-up, and the reducer can count an event twice. If the read model is wrong afterwards, [replay the whole observer](/cli/chronicle/observers/#replay) to rebuild it.

### Partitions reported as failed after an upgrade

**Use a stop-start upgrade across this boundary.** Stop all older Chronicle silos before starting the new version. Older silos may clear the persisted quarantine for a lost partition catch-up without replaying the missed events. Do not use a rolling upgrade across this boundary until mixed-version behavior has been verified.

After upgrading directly from an older version, a partition can be listed as failed because its catch-up stopped and Chronicle has no reliable position to continue from. This concerns only state that was saved while a catch-up was unfinished:

- Before 19.124.0: any partition that an observer catch-up was holding when Chronicle stopped.
- Before 19.124.0: a partition whose own catch-up had failed, was lost or had not started its work yet. One that was stopped while running continues after the upgrade.

A partition can also be listed because a replay of that partition stopped before it was done and no job continues it. Some of its events may then be missing. This can happen after an upgrade or later, for example when Chronicle stopped during the replay. Chronicle does not start the replay again by itself.

If you stop the job of a partition replay yourself, the partition gets no new events until you resume or delete that job. The Workbench lists the partition under **Replaying partitions** in the details of the observer, and the details of the job name the observer and the partition.

Chronicle can start a partition replay of a reducer itself, in place of a catch-up that was lost. If it gets no answer about the job for ten minutes, the partition fails and its read model is rebuilt from every event. If you had already asked for a replay of that partition and it runs first, the same applies to your replay. This never happens for a reactor, so no side effect is repeated. One limit remains: if a server hangs for more than five minutes just before it stores the result of the old job, it can put back a read model that was removed in the meantime. Replay the partition to correct it.

To avoid this in an upgrade, let running catch-ups and partition replays finish before you stop the old version. Otherwise, choose the replay by observer type:

- **Reactor:** [replay each listed partition](/cli/chronicle/observers/#replay-partition). The replay handles all events of that partition again, so the reactor can repeat its side effects.
- **Reducer:** [replay each listed partition](/cli/chronicle/observers/#replay-partition). If the replay [rebuilds the read model](#replay-one-partition-of-a-reducer), the failure clears. If the partition stays failed, replay the whole observer.
- **Projection:** [replay the whole observer](/cli/chronicle/observers/#replay). Replaying one partition does not reset the read model of that partition, so the result can be wrong. The partition therefore stays failed until the whole observer is replayed.

The error stored with the failure tells you to replay the whole observer for a reducer too. That text is older than the rebuild of a single partition and is never changed, because Chronicle uses it to recognize the failure. Follow the list above instead.

Chronicle refuses to retry the partition or clear its quarantine, because neither handles the missed events.

A replay can complete without clearing the failure if it did not record proof of full coverage, for example if it resumed from a checkpoint. The failure also stays if the observer's event types or filters changed while the replay ran and the replay does not cover what the observer reads now. A replay of the whole observer does not record its filters, so Chronicle can not detect that they changed. If you changed the filters during such a replay, replay the observer again. If the partition is still listed as failed and the log says it needs another full replay, start a new full replay of the partition for a reactor, or of the whole observer for a projection. For a reducer, the log says to replay the whole observer.

An observer that can not be replayed has only one way out: the `ClearFailedPartitions` operation. An administrator can call it as the HTTP command `/api/observation/clear-failed-partitions` or through the gRPC `Observers` service. The CLI and the Workbench do not offer it. It discards every failure recorded for that observer, in all its partitions, including their attempt history and pending retries. Nothing is delivered again, so the missed events, and any other event those partitions failed on, stay unhandled. Write down the listed failures before you use it.

### Replay one partition of a reducer

Replaying one partition of a reducer rebuilds the read model of that partition from its first event. Readers see the old read model until the replay is done, and then the rebuilt one. If the partition has no events left to reduce, the read model is removed. If the replay job is missing, the partition waits five minutes before the retry rebuilds its read model; after a restart it waits only for the remaining time if the end of the wait was stored, or starts a new wait if that end is missing.

This requires that:

- The reducer is active, and no other reducer or projection writes the same read model.
- Every silo runs a release that supports it. Finish a rolling upgrade first.
- The namespace is not a branch or a rehearsal.
- The read model is stored in MongoDB, SQL or memory.

If a condition is not met, the replay applies the events to the stored read model instead: wrong values can remain, and events can be applied twice. Chronicle then logs the warning `The read model of partition <partition> was not corrected by the replay`, with the reason. Replay the whole observer to correct it.

Replaying one partition of a projection does not rebuild its read model.

### Replay and side effects

Both retry and replay can deliver an event that a handler has seen before. Make external effects idempotent: processing the same delivery again must not create an unintended duplicate, such as a second payment or notification. A handler can finish an external call and then fail before Chronicle records its progress. [Delivery identity](/chronicle/reactors/delivery-identity/) explains how to recognize that repeated delivery.

Replay has an additional boundary: only replayable observers can replay, and reactor replay rules determine which handler runs. In the .NET client, `[OnceOnly]` on a reactor class makes the whole reactor non-replayable; on a method it excludes that handler during replay. A `[Replay]` handler can provide different behavior for replayed events. Neither attribute prevents duplicate work during an ordinary failed-partition retry. See [Once only](/chronicle/reactors/once-only/) and [Replay](/chronicle/reactors/replay/).

For a projection, a full replay rebuilds the read model. Projections with `Global` or `Both` scope reject namespace-local replay because their read-model storage is shared across namespaces and needs a coordinated rebuild. For supported replays, follow [Rebuild a read model](/chronicle/scenarios/rebuild-a-read-model/), then check the job result and the resulting data. Request acceptance is not evidence that the rebuild has completed.

### Interrupted full replays

A projection or reducer replay does not start over in the same job. If Chronicle can establish from the complete saved plan that none of the steps started, and a replacement is allowed to start, it marks the interrupted job `Failed`. The observer can then start a fresh job. If a step may have started, the existing job can resume only with its replay context. Missing or unreadable context leaves the job held rather than starting a second rebuild. Starting a replacement can also be blocked while projection-generation initialization is in progress.

Chronicle warns when it first holds the job and then at most once an hour while the job stays active. Inspect the warning and the recorded job and step states with [`jobs get`](/cli/chronicle/jobs/). A `Stopped` status does not establish that all earlier work has finished. Before removing a held job, stop or restart every silo that ran it. Removing the job alone does not drain its work.

The stored step check is not a dispatch barrier. A start call already in flight can reach a step after the check. Generation initialization can also begin between the replacement check and the new job's admission check. Neither window is bounded by the observer watchdog interval.

## From application code

A client can also retry a failed reactor partition or clear its quarantine programmatically. See [Retry one reactor partition from a client](/chronicle/troubleshooting/#retry-one-reactor-partition-from-a-client).

## Next

If you have not identified the failed event yet, start with [Diagnostics](/chronicle/operations/diagnostics/). Once the cause is understood, follow [Recover a failed partition](/chronicle/operations/recover-a-failed-partition/) to apply the recovery and verify its output.
