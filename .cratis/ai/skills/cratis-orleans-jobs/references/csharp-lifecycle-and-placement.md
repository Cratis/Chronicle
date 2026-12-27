<!-- cratis-ai-managed: skills/cratis-orleans-jobs/references/csharp-lifecycle-and-placement.md -->
# Lifecycle, recovery and placement

## Contents

- Stop, drain and delete
- Resume and retry
- Admission and quiescing
- Stages, windows and attempts
- Outcome delivery and the watchdog
- Recovery after a silo is lost
- Retention
- Placement
- Step grain operations
- Custom storage and wire contracts

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->
## Stop, drain and delete

Use the local jobs service for all three; it answers "not found" or "unknown job type" instead of guessing (route to the owning job service if this host does not register the type). Exceptions propagate.

- **Stop** is accepted once the job has persisted it; its steps finish stopping afterwards. Acceptance is not quiescence.
- A **step stop** waits up to the step stop timeout for its work and started callbacks, then answers "stop timed out". A timed-out step is still running: its callbacks are refused `Closed`, and it reports itself stopped exactly once when the work settles. Keep the timeout below the Orleans response timeout.
- The job never waits on its own steps when it stops or is removed. Deactivation (graceful shutdown) writes no final status and reports nothing; the step stays `Scheduled` or `Running` for recovery.
- The outcome is what the work produced: work that finished as the stop arrived reports success, not a stop.
- **Stop-and-drain** persists `Stopped` with a pending drain, asks each step to stop, persist and answer, and returns `Drained` only when every step answered, or `TimedOut` - call again; it then asks only undrained steps. Zero timeout polls. The timeout is capped below half the Orleans response timeout.
- `Drained` guarantees: no step work or callback runs, outcomes and last checkpoints are stored, stop hooks ran, job state is persisted. It does not cover work your hooks or steps started without awaiting, nor calls already on their way to your own grains - stamp such calls with your own revision.
- A pending drain survives the job's silo; the job finishes it on next activation and resume refuses with `JobCannotBeResumed` until then.
- Never wait for a drain from a grain the job calls back into - it deadlocks. Poll with zero timeout from a timer or an interleaving method, and keep hooks and the can-resume check read-only or interleaving.
- **Delete** removes the job: it stops steps first; a completed job refuses (`JobIsCompleted`, retention removes it); `CouldNotPersistRemoval` is retryable. Steps keep re-reporting their stop with growing delay until the job stores it; acceptance is not physical deletion.

## Resume and retry

- The manager's resume answers true when the job was taken forward and false on any refusal. Resume-if-running acts only on `Running` jobs and is a no-op otherwise.
- Resuming a job that completed with failures does nothing. A job that opts in to retrying failed steps returns to `Running` and runs each failed step as its next attempt; jobs with stages do not support it.
- A resume overtaking a pending step stop is safe: the step defers the new start until its stop has reported, and the job ignores the late stop. A success or failure from the earlier execution still counts once.
- If the before-resuming hook fails for a job that was `Stopped` with every step accounted for, the job stays `Stopped`, the stopped hook runs again, and resume reports failure. A job left `Running` is retried by the watchdog; a `Stopped` one needs an explicit resume. Fix the hook's cause before retrying.

## Admission and quiescing

- Admission is asked at start (after the already-exists checks, before anything is written), on every resume path including recovery, and before each later stage.
- Refusal at start: `NotAdmitted`, nothing written. Refusing a stopped job's resume writes nothing. Refusing a running job's resume persists it `Stopped` with a pending drain. Refusal between stages stops the job; the stopped hook runs once.
- Throwing or not answering in time is a failure (`Unknown`), not a refusal: nothing changes. With admission registered, a missing stored request is an operational failure.
- The admission check runs in the job's non-reentrant turn: never call that job, its steps, the jobs service or manager, or a non-interleaving grain that may be waiting for this job.
- Not asked: retrying failed steps and a step's own retry attempts.
- To change what existing jobs may do: stop-and-drain the running ones first, then refuse them.

## Stages, windows and attempts

- Without stages every step starts at once (bounded per job by max concurrent step starts) and the silo throttle decides how many run. Prefer this.
- With stages, every step of a stage reaches an outcome before the next stage starts; within a stage steps run in parallel. All steps are prepared up front, so a later step reads earlier results when it performs, not when it prepares.
- A failing stage is a barrier by default: later steps become `Unreachable` and the job ends `CompletedWithFailures`. A best-effort stage continues instead. Each later stage asks admission again; on resume the job continues from the stage it reached.
- Start returns when the first stage runs; later stages report start failures through the job.
- A window of max active steps keeps that many steps active and starts the next as each finishes; unstarted steps stay prepared, count as stopped when the job stops and start again on resume.
- With more than one attempt, a failed attempt is retried after a doubling backoff if the job's should-retry decision allows; it counts as a failure only when attempts run out. A stop or removal counts pending attempts as failed, and after reactivation a waiting attempt counts as final.

## Outcome delivery and the watchdog

- A step persists its terminal status and then delivers it to the job, retrying with a doubling delay up to the delivery limits. Exhausted delivery does not fail the step; the watchdog accounts for the stored outcome. The job counts each step and attempt once.
- Successful step state is deleted, failed step state is moved to failed-step storage, stopped state is kept. Persist required output idempotently in step work before returning success. `OnStepCompletedOrStopped` can repeat or be bypassed by reconciliation; use it for optional reactions.
- Every watchdog interval (and soon after activation) a running job counts its steps by status in storage, completes when all are done, retries steps whose start threw on resume, fills the window and, with leases on, restarts steps whose owner silo is gone and whose lease expired. Turning off `JobWatchdogInterval` removes that reconciliation and those retry paths, not the job's independent attempt-backoff timer or the step's outcome-delivery retries.
- When the before-resuming hook keeps failing on a `Running` job, the watchdog retries it with growing gaps and does nothing else for that job until it succeeds.

## Recovery after a silo is lost

- The host call installs recovery: when a silo becomes active, and when a member is declared dead, the job managers rehydrate. With a key catalog the oldest active silo runs the pass; without one each survivor recovers the keys it remembers. Failed keys retry with a doubling delay up to a minute.
- Rehydration resumes `Running`, preparing and starting jobs (oldest first, bounded by max concurrent rehydration) and finishes stops their silo could not finish. `Stopped` jobs and finished jobs are never resumed. A job interrupted while preparing continues from its saved plan; one without a plan is refused (`MissingStepPlan`) - remove it, or let dead-job cleanup do so after the threshold. Never delete a live job that has a saved plan.
- Recovery keeps job id, key and stage. During preparation it reruns validation and initialization for steps without a durable prepared marker. Only unfinished prepared steps dispatch, and all stages prepare before the first stage executes. Recovery uses no reminders.
- The key catalog must list every scope and namespace pair passed to the managers (not database names), including the default namespace, on every silo. It runs outside any request: no request- or tenant-scoped services, no current user.
- Known gap: a lost acknowledgement of the `Running` write can leave a job idle; an explicit rehydrate, a restart or a membership change recovers it.

## Retention

- Success removes the job unless it is kept. Completion with failures keeps it by default. Kept terminal jobs and `Failed` jobs are removed after the terminal retention (infinite keeps them).
- The terminal status is written before state is cleared; a failed terminal write is retried without rerunning the completion hook.

## Placement

- By default a job activates on the silo with the most headroom among those that host its class; steps follow the cluster's default placement. Interchangeable silos need nothing more.
- Opt in per kind: job placement and step placement, each with the default strategy or your own director. A director registered with the type-specific call wins whatever the order, replaces any placement attribute on job or step classes and must be registered identically on every silo. Every participating silo must support the selected strategy.
- A director answers promptly, never calls grains or storage, and throws "no eligible worker" when no silo qualifies: while preparing a step the job ends `Failed` (start answers `Unknown`); while starting a prepared step that step counts as failed; while resuming the job stays `Running` and the watchdog retries each interval - in memory only, not durable.
- Size each silo's throttle from its silo metadata when machines differ; a missing or invalid value falls back to the options limit.

## Step grain operations

Job orchestration drives these; applications use the jobs service and step overrides instead.

- Prepare (typed request) - validate and initialize; untyped request, optionally with stage, also marks prepared and attempts a state write.
- Start (parent grain id) - dispatch a prepared step; repeated starts do not duplicate work.
- Retry (parent grain id, attempt) - dispatch a failed step's next attempt after backoff.
- Stop (removing flag) - stop a step, or stop and remove it.
- Report status change (status) - persist the step status.
- Report failure (error) - report a step failure to the parent job.
- Read step state - inspect without driving the lifecycle.

## Custom storage and wire contracts

- Persist the complete job state, including the stop-finalized flag and the lists of counted completed and stopped steps. Counted outcomes can grow large for resumed jobs; the job logs a warning at 100,000 entries.
- Persist the step attempt and lease; the defaults are attempt 1 and no lease. Counting steps by status (`CountByStatus`, also per execution) and `GetUnstampedStepIds` have defaults that read the steps; override them with cheaper queries.
- Implement the conditional `IJobStorage.RemoveTerminal` overloads (job ID, terminal status, execution ID, cutoff in one conditional delete; the four-argument overload also matches the status-history count `expectedStatusChanges` in that same delete): their default reports `NotSupportedException` and deletes nothing, so automatic clear and retention stay off. Implement `IJobStepStorage.RemoveUnstampedForJob(jobId, stepIds)` too; its default removes nothing.
- `IJobStorage.GetJobsExcludingFinalizedStops(statuses)` is what the jobs manager reads when it rehydrates after a restart. It leaves out only a job that is `Stopped` with the stop-finalized flag set; a `Stopped` job whose stop is not yet finalized and every `Removing` job must still be returned, or their stop hook and cleanup never finish. The default filters the result of `GetJobs`, which loads every stopped job; override it to filter in storage.
- Treat request, result and state types as wire contracts: add members, never rename or retype; never rename or move grain interfaces or classes, which are part of the wire identity.
- An empty plan, one within `MaxInlineStepPlanSize`, or one without a backend plan store or confirmed silo support stays inline. An external plan needs both its store and the job's persisted plan reference and incarnation; keep them together while a job can still recover.
