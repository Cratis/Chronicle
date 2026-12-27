---
name: cratis-orleans-jobs
description: Use when designing, hosting, recovering or testing Cratis Choreography jobs, worker grains or grain state machines. Not for branching or waiting workflows or live Chronicle operations.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-orleans-jobs/SKILL.md -->

# Recoverable Choreography jobs

## Contents

- What a job is
- Choose the building block
- How a job runs
- Default path
- Rules that keep jobs correct
- Capability catalog
- Verify

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp); only the project's languages are installed.

Choreography is C#-only: TypeScript, Kotlin, Java, Go, Elixir and Python applications call the service that owns the job through its API.

## What a job is

A job grain plans and dispatches work from one serializable request. Each step grain works off its grain turn and reports an outcome per attempt. Durable jobs storage saves the request, plan, progress and step state for recovery.

A job id and job key (scope and namespace) address a job. The key selects storage and, if configured, tenant context. Chronicle uses its store and namespace.

Work is **at least once**. Resume can repeat work since the last durable checkpoint. Protect external effects with receiver-side idempotency; checkpoints do not commit external writes atomically.

## Choose the building block

| The problem is | Use |
| --- | --- |
| A body of work that must not be lost, split into pieces that can run in parallel or in ordered stages | Job |
| One in-memory piece of background work that must not block a grain's turn and may be lost with the grain | Worker |
| One grain whose behaviour depends on which state it is in | State machine |
| A grain whose state follows Chronicle events | Event-sourced state machine |
| An internal process that branches, waits durably, or needs explicit per-item branches and a join | Choreography workflow - use the `cratis-choreography-run-workflow` skill |
| Request-scoped logic or a simple entity | A plain Orleans grain |

Fan-out alone does not call for a workflow: use a job when every item is a planned step that must finish. Nor does a Chronicle event: a reactor handles a straightforward reaction. Give an internal workflow a durable journal, such as Chronicle. Do not model a wait as a blocked step.

These blocks are for Cratis engineering services already on Orleans. Applications model a multi-step process, waits and deadlines included, as facts, reactors and a work-list read model.

## How a job runs

1. **Start.** Ask admission if registered; refusal writes nothing. Persist the request and `PreparingJob` before planning. The complete plan must round-trip the host's JSON options and be durably attached to the job before step preparation. If interrupted before the plan is attached, recovery refuses `MissingStepPlan`; it does not rerun the planner.
2. **Prepare.** Validate and initialize steps in **all** stages before any stage executes. Do not depend on earlier-stage output during preparation; read it during work. Recovery skips only steps durably marked prepared, so initialization must be safe to repeat. Copy the inputs into step state; the work does not receive the request.
3. **Dispatch.** Steps start a bounded number at a time per job; a per-silo throttle bounds how many step bodies run at once. Start returns once the first stage runs (or, with background start, once the job is durable).
4. **Perform.** The step's work runs off the activation on a deep copy of its state. Changing that copy persists nothing; durable changes go through an activation callback and a (debounced) checkpoint.
5. **Report.** A step persists its outcome, then delivers it to the job with retries; the job counts each step and attempt once. When enabled, a watchdog reconciles stored outcomes even if their delivery retries are exhausted.
6. **Finish.** A failed step (a failed result or an exception) is counted while the others finish; the job ends `CompletedSuccessfully` or `CompletedWithFailures`. A successful job removes itself unless kept; a job with failures is kept until retention cleanup.

Job statuses: `None` (unset), `PreparingJob`, `PreparingSteps`, `StartingSteps`, `Running`, `CompletedSuccessfully`, `CompletedWithFailures`, `Stopped`, `Failed`, `Removing`. Step statuses: `Unknown` (unset), `Scheduled`, `Running`, `CompletedSuccessfully`, `CompletedWithFailure`, `Stopped`, `Failed`, `Removing`, `Unreachable`.

## Default path

Names are illustrative: a "reindex" job that plans one step per shard.

1. **Define** the marked request, job and step grain contracts and state. Plan one step per shard; leave scheduling hooks at their defaults.
2. **Implement** validation, initialization and idempotent work. Persist required output before reporting success.
3. **Host** with Choreography, MongoDB jobs storage and a recovery catalog listing every scope and namespace on every silo. Use in-memory storage only for local work.
4. **Start** with the local jobs service. Branch on start errors; acceptance is not completion.
5. **Observe** progress through the scoped jobs manager. **Stop, drain or delete** through the jobs service.

See Define a job, Define a step, Host the silo, and Lifecycle, recovery and placement in your language reference.

## Rules that keep jobs correct

- **Keep wire identities stable.** Add request/state members without renaming or retyping. Do not rename or move live step types. Pin job type names if needed.
- **Use activation callbacks, never call your own step grain.** Capture inputs, call out, commit in a second callback. Never call another grain or await a second callback inside one.
- **Send outside input to the job.** Persist it in job state and keep the job if the input must survive success. Do not write live step state from outside.
- **Keep hooks idempotent.** Stop and step-completion hooks can repeat; reconciliation can bypass the step hook. Check write errors separately from callback refusal.
- **Attempt backoff is in memory.** A pending failed attempt counts as final after reactivation.
- **Register consistently across silos.** A silo without admission admits everything. Missing jobs storage fails at first job activation, not host startup.

## Capability catalog

One line per capability; exact names and shapes are in your language reference.

**Define a job**

- Job base over request and job state; job grain interface over one request; job-request marker - every job.
- Job-type attribute - pin the stored job type name before renaming or to resolve a name clash.
- Plan steps (required) - return the complete plan for a start; recovery does not replan.
- Create step (step interface, request) and create step with stage - one plan entry per piece; stages order pipelines (`First` is the default stage; gaps between stage values are fine).
- Keep after completed (default off) - keep a successful job queryable, or keep outside input it recorded.
- Keep after completed with failures (default on) - turn off for short-cadence jobs that report failures elsewhere.
- Start steps in background (default off) - start returns once the job is durable; step start failures are only logged.
- Max active steps (default from options) - per-job window; the next step starts as one finishes.
- Can retry failed steps (default off) - allow the manager's retry-failed-steps; unavailable for jobs with stages.
- Should retry step (step id, result, attempt) - retry a timeout but not a rejected input; default retries while attempts remain.
- Step retry delay (failed attempt) - compute your own backoff.
- Failure behaviour for stage - stop the job (default: later steps become `Unreachable`) or continue with the next stage for a best-effort stage.
- Active silos - override which silos the lease watchdog treats as alive.
- Before starting steps / before resuming steps hooks - work that must precede the first or the resumed dispatch.
- Before dispatching steps hook (context says initialization may be incomplete) - idempotent initialization needed on both start and resume; failure dispatches nothing.
- All steps completed / failed to prepare / stopped hooks - react to the outcome; the stopped hook also runs on removal and may run again.
- Step completed or stopped hook (step id, result) - react to reported outcomes, not the sole path for durable output.
- Can resume - refuse a resume; job details - display string for the job.
- Job members: id, key, request, own reference, storage, all-steps-succeeded flag, write state (inspect its result).

**Define a step**

- Step base over request, result and step state; step grain interface; step state base (status, attempt, progress, lease, stage, name).
- Prepare step - validate the request; prepare errors are `Unknown`, `WrongRequestType`, `CannotPrepare`, `UnexpectedErrorPreparing`.
- Initialize state - after successful validation; populate state without assuming the initialization runs only once.
- Perform step (state snapshot, cancellation) - the work; an exception counts as failure.
- Create cancelled result from current state - partial result for a stopped run, or none.
- Step result: succeeded (optional value) or failed (error or messages); read back the full result or the error.
- Activation callback, with or without a value - run on the activation; refused as `NoRun`, `StaleRun`, `Closed` or `Cancelled`; the queue token cancels only callbacks that have not started.
- Debounced checkpoint / flush checkpoint / write state - make progress durable; any status write flushes.
- Checkpoint after every batch (default off) - shrink the redo window at the cost of writes.

Leave the step grain's lifecycle operations (prepare, start, retry, stop, status and failure reports; see Lifecycle, recovery and placement in your language reference) to job orchestration; applications use the jobs service and step overrides.

**Start and manage jobs**

- Jobs service: start (key, request), start (key, job id, request), stop, delete, restart (failed job whose steps never ran), resume-failed (failed job from its prepared checkpoint; only once every silo runs 2.18+), stop-and-drain (timeout; zero polls).
- Start errors: `NotAdmitted` (nothing written), `AlreadyBeenPrepared`, `AlreadyCompleted`, `InvalidStepPlan`, `CouldNotPrepareJobSteps`, `NoJobStepsToStart` (empty plan, job completes), `FailedStartingSomeJobSteps` (job **is** running), `AllJobStepsFailedStarting`, `NotFailed`, `StepsMayHaveRun` (restart refused), `CompletionPending`, `RestartConflict`, `NamespaceRefused` (jobs storage refused the scope and namespace, e.g. a database owned by another tenant; nothing started), `Unknown`.
- Stop result: stopped, not found, unknown job type, refused (`JobIsCompleted`, `JobIsNotRunning`, `CouldNotPersistStop`, `Unknown`).
- Delete result: deleted, not found, unknown job type, refused (`JobIsCompleted`, `JobIsAlreadyBeingRemoved`, `CouldNotPersistRemoval`, `Unknown`).
- Drain result: drained, timed out (call again), completed, not found, unknown job type.
- Jobs manager for (scope, namespace): rehydrate, start (generic), resume (true/false), resume-if-running, stop, retry failed steps, delete, jobs of type, jobs by query (type, statuses, created before, skip, take - default 100), all jobs, clean up dead jobs.
- Resume outcomes: success, `JobIsCompleted`, `JobAlreadyRunning`, `JobIsNotRunning`; cannot resume: `JobIsNotPrepared`, `JobCannotBeResumed`, `NotAdmitted`, `MissingStepPlan`, `NotFailed`, `Unknown`; or steps failed to resume.
- Retry failed steps: count of steps run again, or `Unknown`, `NotSupported`, `JobIsNotCompletedWithFailures`, `CouldNotPersist`, `CouldNotStart` (failed steps reopened but not started again).
- Job grain: stop, resume, resume-if-running, resume-failed, restart, remove, retry failed; job drain: stop-and-drain (drained, timed out, completed).
- Job state: status and status history, progress (total, successful, failed, stopped, unreachable steps; completed, stopped, has-failures), created, request, plan, pending drain.
- Step stop errors: timeout (not quiescent), report failed, write failed.

**Host the silo**

- Co-host options: enabled, clustering mode, cluster and service ids, database and connection settings, grain storage, workflows and patching (flags and callbacks), local preset.
- Self-hosted silo - use only for independently hosted Orleans; register Choreography explicitly.
- MongoDB jobs storage - shared client, database name resolver, retry count and base delay.
- SQL jobs storage - resolve database options by scope and namespace; built-in migrations own the schema.
- Jobs storage - in-memory: development and tests; nothing survives the process.
- Reset jobs storage - after emptying or recreating a database behind the job system.
- Recovery key catalog - list all scope/namespace pairs without request services.
- Jobs recovery registration - add when self-hosting.
- Admission (key, id, type, request) - refuse start, resume or later stages; first refusal wins.
- Tenancy (current tenant, tenant by key, establish tenant) - bind grain calls to the right tenant.
- Job and step placement - use the built-in strategy or your own director for eligible workers.
- Per-silo parallelism metadata - size throttles per machine.
- Step throttle - cap step bodies per silo; substitute in specs.

**Jobs options** (register one constructed instance)

- Max parallel steps (default processor count minus one, at least 1) - per silo.
- Max concurrent step starts (16) - per job start or resume.
- Max active steps per job (all) - window size.
- Max step attempts (1) - attempts before a failure counts.
- Step retry backoff (5 s) and max step retry backoff (5 min) - doubling delay between attempts.
- Step checkpoint batch interval (100) and step checkpoint flush interval (5 s) - debounced checkpoint durability.
- Step stop timeout (10 s) - how long a step stop waits for work to settle.
- Step lease timeout (off) - heartbeat lease; the watchdog restarts a step only when its owner silo is gone and the lease expired.
- Job watchdog interval (1 min) - storage reconciliation and watchdog-driven restarts; zero or infinite disables the watchdog, not attempt backoff or outcome delivery.
- Step delivery max attempts (10), step delivery retry delay (1 s), max step delivery retry delay (30 s) - outcome delivery.
- Max inline step plan size (1 MiB) - externalize larger plans only with a plan store and confirmed support on every silo hosting the job; otherwise inline.
- Unresolvable job timeout (1 h; zero or less disables) - cleanup fails a preparing job whose type is not registered.
- Terminal job retention (7 days; infinite keeps) and max terminal jobs per cleanup (100) - retention cleanup.
- Dead job threshold (1 h), cleanup cadence (1 h), max concurrent cleanup (4) - removal of jobs stuck preparing.
- Max concurrent rehydration (8) - jobs resumed at once during recovery.

**Workers**

- Worker grain base over request and result, with a matching grain interface (Guid key) - one in-memory background task per grain.
- Start (optional cancellation, checked only before the work begins) - refuse while a task is active or after success; a failed or stopped run can start again once cleared.
- Work status: `NotStarted`, `Running`, `Completed`, `Failed`, `Stopped`; exception of a failed run.
- Get result - never waits: the result (value, error `None`/`Cancelled`/`WorkerError`/`PerformingWorkError`, exception) or `NotStarted`, `NotFinished`, `WorkCancelled`.
- Limits: no durability, no cancellation inside the work (hold your own cancellation source), no concurrency cap; keep the grain alive yourself if idle collection must not end the work. Work that must survive, retry or report progress is a job step.

**Test a step**

- Begin a test run on a step hosted in a test silo (optional stand-in scheduler) - without a run every activation callback is refused `NoRun`.
- Perform (state) - runs the work off the stand-in activation and returns its result; closes admission when it returns.
- Stop (cancel, admission stays open) and close admission (refuse new callbacks, work continues).
- Activation, is-on-activation, cancellation, admission open, callbacks settled - assert state changes happen only in callbacks; await settlement first.
- A second live run or a superseded run fails; a run records and delivers nothing to a job.

**State machines** - see State machines in your language reference for declarations and transition order.

- Stored machine base - register a named grain storage provider, or supply storage directly when the grain owns that dependency.
- Stored state base - persist the current state type so activation can restore it without repeating entry actions.
- Create states (required) - declare the state objects for the machine.
- Initial state - choose first entry when no current state is recorded.
- Activation hook - initialize from storage before states are created.
- Resolve activation state - choose the activation state from stored data when the default is insufficient.
- Transition to (generic or runtime type) - request a move; a refused transition does nothing.
- Can transition to (generic or runtime type) - test a guard when a caller needs to branch.
- Current state, states, active-state flag and grain identity - inspect the machine or identify action context.
- Before/after entering and before/after leaving hooks - machine-wide work around each state change.
- State base and allowed transitions - define which moves a state offers.
- State transition guard - make an allowed move conditional on stored state.
- Enter and leave hooks - compute stored state before the corresponding actions run.
- Define actions (entry, running, exit), or override the three action lists - choose which phase owns each action.
- Assign a machine to a state - test the state with a substitute.
- Add a custom action - use when the built-in actions cannot express the work.
- Run code - perform local work against the action context.
- Call a service (typed or via the service provider) - resolve a dependency for an action.
- Run a process (individual arguments) - run a known executable without a shell.
- Run a process (argument sequence, optional working directory and timeout) - control where it runs or bound runtime.
- Transition action - request a state change from an action.
- Start workflow action (id, trigger, optional scope) - hand off to a workflow.
- Execute command action - invoke an Arc command.
- Append event action (optional target) - record a Chronicle event.
- Read actions - inspect the builder's list.
- Build actions - compose one ordered action.
- Event-sourced machine base and string-keyed grain contract - use a Chronicle read model instead of grain state.
- Event-sourced key and model - access the addressed source and current read model.
- Refresh (event type and context) - delivery entry point; leave it to Chronicle integration.
- Define projection - declare the read model projection if one is not already registered.
- Define transitions (on event, optional guard, target state) - route delivered events to state changes.
- Resolve state - derive the activation state from the model; keep it consistent with event-driven transitions.
- Model-changed hook - react to a refresh before evaluating transitions.
- Look up the grain (composite key, store and source, or store name, source and optional namespace) - address the right model instance.
- Register event-sourced machines (silo or services) - wire discovery, projections and reactors.
- Discover machines (default on) - automatically find machine classes.
- Explicit machine types - add machines or select only named classes when discovery is off.
- Catch-up timeout and poll interval - bound how long a materialized model can delay event handling and how often it is checked.

## Verify

Specify plan failures, replay, stop/resume refusals, stage failure, retention and failed writes. Test restart recovery with durable storage and SQL migration permissions if applicable. Never validate examples against a live store.
