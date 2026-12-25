---
title: Recover a failed Chronicle partition
description: Recover a failed Chronicle partition after fixing its cause, choose retry or replay, handle quarantine, and verify processing and output.
---

Recover a failed partition in Cratis Chronicle by resolving the cause, then retrying the failed event or replaying history if its state needs rebuilding. A partition is the unit of event processing held back by the failure; other partitions can continue unless the observer itself is stopped or quarantined.

Use the Cratis CLI runbook [Fix a stuck observer](/cli/scenarios/fix-a-stuck-observer/) for the commands. The decisions below help you choose the right action before running them.

## Before you start

Follow [Diagnostics](/chronicle/operations/diagnostics/) to identify the event store, namespace, observer and partition, read the exception and check for recovery jobs already in progress. Restore a failed dependency or fix and redeploy the handler as the error requires. Retrying while the cause remains can fail at the same event again.

If the handler performs external work, check whether that work completed before the failure was reported. A retry can deliver the event again, and a replay can revisit earlier events too. Make those effects safe to repeat before starting recovery; [Delivery identity](/chronicle/reactors/delivery-identity/) explains how to recognize repeated deliveries.

## Pick the recovery

First decide whether the existing state is correct. Retry resumes processing; it does not undo bad state written before the failure. Replaying the whole observer rebuilds a read model. Replaying one partition handles its events again. For a reducer, that also rebuilds the read model of the partition [when the conditions are met](/chronicle/operations/recovering-from-failures/#replay-one-partition-of-a-reducer); for a projection, it does not reset what is already stored.

- If the state is correct and the cause is resolved, [retry the partition](/cli/chronicle/observers/#retry-partition). It resumes at the earliest event not known to have been handled, without resetting the accumulated state. Events from that position can be delivered again. A failure recorded by an earlier Chronicle version does not store this position. For a reactor or webhook, its first retry then starts at the earliest failed event Chronicle still has on record, even if later retries got further. For a projection or reducer, it starts where the partition was deferred, or else at the last recorded failure. An earlier event can then be missing from the read model; Chronicle logs a warning when that is possible, and a [full observer replay](/cli/chronicle/observers/#replay) rebuilds it. Review reactors that are not idempotent before that retry.
- If a reactor must handle all of one partition's events again, [replay the partition](/cli/chronicle/observers/#replay-partition) from its first event.
- If the read model of one reducer partition is wrong, [replay the partition](/cli/chronicle/observers/#replay-partition). Check [the conditions](/chronicle/operations/recovering-from-failures/#replay-one-partition-of-a-reducer) first. Chronicle logs a warning if the replay did not rebuild the read model; then replay the observer.
- If the read model of a projection is wrong, even for one partition, or a projection or reducer change requires a rebuild, [replay the observer](/cli/chronicle/observers/#replay). Follow [Rebuild a read model](/chronicle/scenarios/rebuild-a-read-model/) for the full read-model workflow.

Check quarantine before starting the chosen action. If the observer itself is quarantined, [clear the observer quarantine](/cli/chronicle/observers/#clear-quarantine) first. That action does not release individually quarantined partitions.

A quarantined partition refuses retry. [Clear its quarantine](/cli/chronicle/observers/#clear-partition-quarantine) to reset the retry budget; by default this also starts a retry, so do not immediately submit a second one. The CLI offers `--no-retry` when you want to clear without requesting an immediate retry. This command requires Chronicle 19.29.0 or later. Read its result before proceeding: clearing a partition can succeed while its retry is blocked by observer quarantine.

Replay also requires a replayable observer. In the .NET client, `[OnceOnly]` on a reactor prevents its replay; on a method it excludes that handler from replay. A replay cannot force an excluded handler to run. See [Recovering from failures](/chronicle/operations/recovering-from-failures/) for the recovery behavior and side-effect consequences.

## Done when

A command returning successfully does not prove that processing has finished. Confirm the result in the same event store and namespace:

- The partition no longer appears in [`failed-partitions list`](/cli/chronicle/failed-partitions/#list).
- The observer is running and has processed the relevant events. Its position advances if more matching events arrive; an idle observer need not keep moving.
- For a replay, [the job](/cli/chronicle/jobs/) has completed successfully. After replaying a projection or reducer observer, or one partition of a reducer, the rebuilt read model matches the expected state.
- The expected external work is accounted for, including any effect that completed before the original failure. Check that repeated deliveries did not produce unintended duplicates.

If the partition fails again, inspect the new exception and attempt history through [Diagnostics](/chronicle/operations/diagnostics/) before choosing another action.
