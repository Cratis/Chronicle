---
title: Rebuild a Chronicle constraint index
description: Start and monitor an explicit unique or closing constraint index rebuild with ReindexConstraints, without changing the registered declaration.
---

Use `ReindexConstraints` to repair persisted claims or closures without editing and re-registering a declaration. The command starts the existing durable reindex job; it does not rewrite event history or change constraint definitions.

## Select the recovery scope

Choose the event store, namespace, and event sequence that hold the affected index. Supply the registered constraint names for a narrow repair, or use an empty `constraintNames` array to rebuild every applicable unique and closing constraint. Unknown names, unsupported constraint kinds, names that do not apply to the sequence, and an empty applicable selection are refused. An outstanding reindex job on that sequence also refuses a new request.

The command uses `AdministratorOperations`. On the System store and kernel scope, destructive-operation enforcement requires an administrator even while the broader operations policy is in audit mode. Ordinary event stores retain their own authorization rules. Authenticate through the kernel's normal operator session before making the request.

## Start the rebuild

Send an authenticated `POST` to `/api/events/constraints/operator/reindex-constraints`:

```json
{
  "eventStore": "example-store",
  "namespace": "default",
  "eventSequenceId": "event-log",
  "constraintNames": ["UniqueEmail"]
}
```

On an authenticated .NET connection, call `services.ConstraintIndexes.ReindexConstraints(request)`. The generated gRPC method is `Cratis.Chronicle.Contracts.Events.Constraints.Operator.ConstraintIndexes/ReindexConstraints`. Its request contains `EventStore`, `Namespace`, `EventSequenceId`, and `ConstraintNames`.

Check the command result for authorization, validation, and execution errors before reading `Response` (`response` over HTTP). A successful result returns a job ID, which confirms acceptance, not successful completion. If you don't need to wait, return that ID to the caller immediately.

## Overlapping rebuilds

A constraint has at most one rebuild running in a namespace and event sequence.

`ReindexConstraints` is refused while any reindex job is outstanding on that event sequence, also for constraints the job doesn't cover. Wait for the job to end, then send the request again.

A command that passes this check can still be refused, for example because another rebuild started at the same moment or the running jobs couldn't be read. The Kernel keeps that request, and the error says that the reindex is tried again. The rebuild can then start later without a new command, and the error doesn't contain the ID of that new job. A job ID in the error belongs to the job that blocks the rebuild. Look for the job on the event sequence before you send the command again.

Changed constraint registrations and upgrade patches are kept instead, because nobody repeats them. The Kernel handles each constraint they affect separately:

- A constraint that is already being rebuilt with the same definition uses the running job. After a changed registration, the Kernel can rebuild it once more when that job ends, because the job may have read another definition.
- A constraint whose definition changed during a running rebuild is rebuilt again after that job ends.
- A constraint held by a stopped job, or by a job that is being removed, waits until that job no longer holds it. Resume or delete a stopped job to let the rebuild continue. An upgrade patch reports this as a failure and runs again at the next start.
- Other constraints start at once, in their own job.

If a rebuild can't be started, or the running jobs can't be read, the Kernel keeps the work and tries again every few seconds. While only stopped jobs, or jobs being removed, hold the constraint, it checks every three minutes instead. After you delete such a job, the waiting rebuild can therefore take up to three minutes to start.

### Rebuilds after a changed registration

When a changed registration requires a rebuild, the Kernel stores that the rebuild is owed before it stores the new definition. A restart or a failure therefore doesn't lose it. About every five minutes, the Kernel starts what is still owed, until each rebuild has a stored job.

While a rebuild waits, the Kernel logs a warning that starts with `A constraint index rebuild is still owed`. It names the event store, namespace, event sequence, constraint, and reason. Remove the reason, for example by resuming or deleting the stopped job, and the Kernel starts the rebuild on a later pass. You can also start it yourself with `ReindexConstraints`; the warning stops once that job has started.

Know these limits:

- Until the rebuild starts, appends are not refused. The constraint can then accept a duplicate of a value in an earlier event.
- The Kernel makes sure that the job starts, not that it succeeds. If the job fails, or you delete it, use `ReindexConstraints`.
- The Kernel stores owed rebuilds only when every server in the cluster runs the same release, and that release has this behavior. A rebuild lost before then, also during a rolling upgrade, is not found later. If a constraint changed around an upgrade, check that it has a completed job for the new definition, and use `ReindexConstraints` if it doesn't.
- A custom storage provider that doesn't implement `ConstraintReindexObligations` can still lose a rebuild when the Kernel stops, or when only some of the changed definitions could be stored.

### Rebuilds after an upgrade patch

A rebuild that an upgrade patch leaves waiting is held in memory only. A restart can lose it if it had not started. After a restart during an upgrade, check that the affected constraints have completed jobs, and use `ReindexConstraints` if they don't.

### Upgrade with running jobs

Let running reindex jobs finish before you upgrade from a release without this behavior. Jobs that were running at the upgrade are resumed at startup as they were, so two older jobs for the same constraint can still overlap.

## Follow the job

Use the returned ID in the Workbench Jobs view or poll `services.Jobs.AllJobs(new AllJobsRequest { EventStore = …, Namespace = … })` on the same authenticated connection. Check the query result and match the row whose `Id` equals the returned GUID. The high-level equivalent is `eventStore.Jobs.GetJob(id)` on the same store and namespace. Don't match by job type or details, or wait for all jobs to disappear: other jobs may be running concurrently.

- `CompletedSuccessfully` is the only confirmation of success. You don't need to observe `Running` first.
- `CompletedWithFailures` or `Failed` means the rebuild did not succeed. Inspect status changes and job steps for diagnostics. `Stopped` means it stopped and may be resumed; `Removing` means it is being removed. Neither is success.
- While a job is preparing, starting, or running, poll with a delay, cancellation, and a deadline. An initially missing row or transient query error can be retried within that bound. If the row remains missing, the query fails or access is denied, the job was deleted, or the wait times out, report the outcome as unavailable or indeterminate, not successful. Canceling the wait does not cancel the job.

Updated kernels retain successful reindex jobs just like failed ones, so a first poll after completion can still find the outcome. Normal retention applies to every reindex job, whether the operator, a changed constraint registration or an upgrade patch started it. Cleanup runs hourly by default and uses the job's creation time with a default retention of seven days, not seven days after completion. Configuration, a long-running job, or manual deletion can shorten the window. This is not an audit history. Older kernels may remove a successful job before the first poll even if they already expose the rebuild RPC; use both an updated .NET client and an updated kernel to wait reliably within normal retention.

Governed appends are refused with `ConstraintIndexUnavailable` while their index is rebuilding; retry the unchanged append after the job and its handover finish. Unrelated appends can continue.

If the encryption key store is unavailable when the rebuild reads a protected value, the rebuild step fails instead of skipping the claim. Appends that need the affected unique constraint are then refused until the keys can be read and automatic index recovery catches up. The Kernel can take up to half a minute to notice the failed step. If it restarts in that time, recovery still runs, but appends are not refused while it does.

The replay reads only governed event type ids, across all stored generations. Unique constraints include claiming and removal types; closing constraints include closing, reopening, and redaction types. Missing governed schemas still fail the job. Missing schemas for unrelated types do not block it.

Unscoped unique indexes are cleared even when no governed history remains. A scoped unique index is cleared when governed history first encounters that scope; scopes without governed events remain untouched. Progress follows the last governed event processed. Clearing an index without processing an event leaves progress unknown so catch-up can establish it safely.

## Understand closing-constraint recovery

Explicitly rebuilding a closing constraint is retroactive: historical closing and reopening events determine its persisted closures. Merely registering that closing constraint remains non-retroactive. Rebuilding preserves manual closures and closures owned by other constraints.

See [Unique constraints](../constraints/declarative/unique.mdx#rebuilding-an-index) for claim recovery and [Constraints](../constraints/index.md#rebuilding-constraint-indexes) for the enforcement limits.
