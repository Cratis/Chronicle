---
name: cratis-engineering-effect-boundaries
description: Use when publication, persistence, an append, generation, propagation or startup might report success after a partial or unknown failure, or when writing a catch, fallback, stub, retry or exit code around such work. Not for grouping recurring regressions (use cratis-engineering-regression-cluster).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/SKILL.md -->

# Effect boundaries fail loudly

## Contents

- The contract
- When to use this
- How outcomes behave
- Default path
- Capability catalog
- Cratis outcome surfaces
- How it is proven

## The contract

An **effect boundary** is the point where work leaves the process and becomes something others observe: a package published, an event appended, a row written, a file generated, content propagated to other repositories, a release cut, a host reported ready.

> On an effect boundary, **partial success is failure.** No catch-and-continue, no defaulting to success on an unknown outcome. A degraded operation fails the operation, surfaces the delta, or emits an explicit degraded-mode signal.

The reason: callers, pipelines and orchestrators act on the reported outcome, not on the log. A success that hides a skipped member is believed, and the gap surfaces later, far from its cause.

## When to use this

- A `catch`, fallback, default value or retry wraps an operation that publishes, appends, writes, generates, copies, notifies, tags or releases.
- An operation processes a set whose members can fail independently: a fan-out, batch, matrix, per-file generator or per-partition handler.
- A call can return an outcome nobody modeled: an unmapped status, a missing field, an empty result, a timeout, a refusal from a server that lacks a capability.
- Two implementations of one interface exist and only one enforces the behavior, such as an in-memory sibling of a real store.
- A host, container or long-running process can report started or ready after what it started has already failed.
- A checker, wrapper or script produces an exit code that others gate on.

Not for:

- **Pure computation with no effect.** A parser that returns a partial tree to a caller that inspects it is not a boundary.
- **A retry that still reports the final outcome truthfully.** Retrying is not swallowing; reporting success after the retries also failed is.
- **An optional enrichment whose absence is stated in the result.** That is a degraded-mode signal, which is what the contract asks for.
- **Several failures that may share a cause.** Use `cratis-engineering-regression-cluster`.
- **Throughput, latency or resource strategy.** Use `cratis-performance-review`.
- **Whether the operation should exist at all.** That is a scope ruling, not error handling.

## How outcomes behave

What a consumer of any boundary must assume:

- **Success is a claim about every member.** "29 of 36 succeeded" and "36 of 36 succeeded" are different outcomes and must produce different results and summaries.
- **Unknown is its own state.** A timeout after the request left, a lost connection, an unmapped status or a field the server did not send means the effect may or may not have happened. Report it as indeterminate; never count it as success.
- **Missing is not healthy, and zero is not success.** A state the server did not supply is unknown. A default or empty result object proves nothing.
- **Success over an empty set is vacuous.** Without counts, a clean run over zero subjects looks exactly like a clean run over all of them.
- **"Already done" is not "done now".** An idempotent repeat that wrote nothing is success only once the existing effect is shown to be the intended one, by identity and content, never by a status code alone.
- **"Accepted" is not "done".** Work queued as a job reports its real outcome later; a caller that needs it waits for it or reports pending.
- **A fallback can remove a guarantee.** Falling back from a protected operation to an unprotected one silently drops what the caller asked for. Refuse with a named error and send nothing instead.
- **A skipped check looks like a passing one.** When a guarantee depends on a check, the result must say whether the check ran.

## Default path

1. **Name the boundary before writing the handler.** Write down what leaves the process: which package, events, rows, files or repositories. If nothing leaves, stop; the contract does not apply. Done when the boundary and its subjects are named in the change.
2. **Enumerate every outcome the call can produce.** Include each result channel, each status, empty, timeout and refusal, not just the designed ones. Done when each outcome maps to exactly one state from the catalog and nothing falls through to success.
3. **Fail the operation on any degraded outcome.** This is the default because the caller cannot misread it. Surface the delta or emit a degraded signal only under the conditions in the catalog, and state which you chose.
4. **Report the aggregate.** Put attempted, succeeded, failed and indeterminate counts, plus the identity of every failed or indeterminate member, in the returned result and the summary line. Done when a run with one failed member prints a different summary from a clean run.
5. **Carry the verdict out of the process.** Return the failure in the result object or exit code, and keep the child's status before any output filtering. Done when a failing child makes the wrapper fail.
6. **Make sibling implementations agree.** Run one shared specification against every implementation; an unsupported operation throws a named error. Done when the same specification passes for each.
7. **Make process state follow the work.** If startup threw, the host is not ready. Done when a forced startup failure leaves readiness false.
8. **Plant the failure and watch it surface.** Read [failure archetypes](references/failure-archetypes.md) for the probe that fits the boundary, and when two storage providers serve the same windowed read. Done when the planted failure fails the operation, shows the delta or raises the signal, and the clean case still passes.

## Capability catalog

Every permitted response, outcome state, boundary type and guard.

### Responses to a degraded outcome

- **Fail the operation** (default): when any member failing makes the result unusable, or the caller cannot act on partial completion.
- **Complete and surface the delta**: only when members are independent and the caller can act on the remainder; the result lists each failed or indeterminate member by identity, not just a count.
- **Explicit degraded-mode signal**: only when the operation completed by a lesser means, such as a fallback render or a skipped optional step; a typed field or state in the result that the caller must handle, never only a log line.

### Outcome states to model

- **Succeeded**: every member done; reported with the count attempted.
- **Failed**: reported with the reason and the failing member.
- **Partial**: counts plus the identity of each member that did not succeed.
- **Indeterminate**: the effect may or may not have happened; also called inconclusive when a check could neither establish nor rule out its finding.
- **Timed out**: reported with the members still outstanding, never as success.
- **Already done**: an idempotent repeat that wrote nothing, verified against the existing effect.
- **Accepted**: queued as a job; the job reports the outcome.
- **Refused as unsupported**: the receiver lacks the capability; nothing was sent.
- **Refused, retryable**: a transient refusal that wrote nothing, optionally with a suggested delay.
- **Trivially complete**: nothing to do, stated as such so it is not mistaken for evidence.

### Boundary types

- **Publication**: a remote write can conflict or fail after another step succeeded.
- **Generator**: some expected outputs can be skipped or left stale from a prior run.
- **Renderer**: a fallback can omit or substitute content.
- **Host startup**: a dependency or hosted service can fail while the host reports ready.
- **Storage siblings**: several implementations expose the same operation with different enforcement.
- **Fan-out and propagation**: some targets succeed while others fail or time out.
- **Windowed reads**: two providers answer the same query with different rows.
- **Wrappers and checkers**: an exit code or summary can hide a failed stage.

### Guards

- **Counts on every run**: attempted, succeeded, failed and indeterminate, including on success.
- **Target identity**: each failure names its member, so a partial run can be repaired.
- **Exit codes carry the verdict**: for a checker, `0` ran clean, `1` found defects, `2` could not run; interpret an external tool by its documented codes; give "inconclusive" its own code when a check can neither establish nor rule out; never turn interruption or unknown into `0`.
- **Status before filtering**: capture a child's exit status before piping or filtering its output, and accumulate failures across a loop instead of keeping the last one.
- **Truthful retry**: retry only when noncommit is established and the failure is transient, or when the original operation has a verified deduplication or receipt recovery contract. Honor suggested delays, bound attempts and report the final outcome; never retry an unchanged validation failure or a refused key.
- **No weaker fallback**: when the receiver lacks a requested protection, refuse with a named error before sending anything.
- **Stubs throw**: an unimplemented member throws an error naming the member; never return a completed task, a default or an empty collection.
- **Sentinel parity**: values that mean "any" narrow nothing in every implementation, exactly as the persistent one treats them.
- **Verified duplicates**: an already-exists or conflict response counts as idempotent only after the stored identity and content or digest match.
- **Readiness follows startup**: liveness and readiness reflect whether startup completed, so a supervisor never routes to a half-started host.
- **Declared optional outputs**: an output is optional only if the contract says so and its absence is observable; never reclassify a required output as optional to make a check pass.

## Cratis outcome surfaces

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

### Append and verification

- **Append result**: check success, constraint violations, concurrency violations and errors separately; schema violations are constraints, and errors without violations can arise after storage accepted the write.
- **Unknown outcome**: report a timeout, lost connection or explicit unknown as indeterminate; absence of an unknown error does not prove a refusal. Correlation can help find a committed event, but no match does not prove that an in-flight write stopped. Do not resend an unkeyed attempt until noncommit is established.
- **Keyed append** (C#): for a retryable operation that must not duplicate, key every event on the original attempt and preserve keys, destination, payloads and order on retry. A mixed batch is legal, but its unkeyed entries append normally on every attempt; atomicity does not deduplicate them.
- **Keyed outcomes**: distinguish a new write, a matching event already present, and a prior write since erased. Inspect conflicts separately from success; an occupied key with different or unverifiable content is not permission to retry or rekey the same operation.
- **Protection refused**: if a requested key or receipt cannot be honored, fail explicitly rather than dropping protection. Per-event append keys cannot be combined with a receipt or a staged unit; use the receipt path for a receipted unit.
- **Concurrency check performed**: when the result says a requested comparison did not run, do not claim that the decision was protected.
- **Retryable refusal**: when the result confirms a transient refusal that stored nothing (such as an unavailable unique-constraint index), retry the unchanged operation with bounded attempts and honor any suggested delay. Receipt settlement is a separate recovery path below.
- **Prepared content**: capture the serialized event before sending and retain it to compare at a known sequence position; this verifies content, not whether an unkeyed append may safely be repeated.
- **Equal**: the stored content matched; use the expected event position and source to establish which event matched.
- **Different**: the candidate and stored event disagree; do not report the intended write as confirmed.
- **Unavailable**: the service could not compare, for example after redaction; neither a match nor proof of noncommit.

For append construction and decision protection, use `cratis-chronicle-record-event`.

### Units of work and receipts

- **Unit completion**: staging is not persistence. Committed confirms completion; failed exposes violations or errors; rolled back means the unit was discarded; unknown means a technical failure left commitment uncertain, not that it rolled back.
- **Request completion** (C#): when the caller needs the commit verdict, complete before sending headers or body. The automatic adapters do not buffer a response written directly by a handler; after the response starts, middleware can log but cannot replace it with a failure result. See Request completion in your language reference.
- **Occurrence recording**: same identity and payload returns already recorded; a different payload conflicts and invalid payload writes nothing. A superseded lease cannot complete delivery; exhausted attempts quarantine the occurrence for operator recovery.
- **Receipted commit** (C#): use one stable effect key to recover the first durable outcome and response, even if redoing the decision would produce different events. A receipt hit appends nothing; on a miss the events and receipt commit together, and a refused append writes no receipt.
- **Receipt lookup**: read the recorded outcome and response without rerunning the effect; failure to find a receipt is not proof of noncommit.
- **Appended receipt**: use the recorded sequence and event range to identify the original write, not as evidence that a retry appended anything.
- **Unsettled receipt**: this is not a business refusal or proof of noncommit, even when the ordinary retry flag is false. As with a lost acknowledgment, look up the winning receipt or retry with the same effect key. A lookup miss alone is not proof the original attempt failed.
- **No events, unprotected**: record a receipt-only outcome when no read needs checking. It reports newly recorded or returns the winning receipt; it cannot record an appended outcome.
- **No events, protected**: commit the receipt with zero events and the required concurrency checks; a rejected scope writes no receipt. Never substitute a receipt-only write to bypass a check.
- **Terminal refusal**: record it explicitly as a receipt-only outcome when no read protection is required; never record a transient storage failure, concurrency conflict or unsettled receipt as a terminal refusal.

For delivery and occurrence handling, use `cratis-chronicle-react-to-fact`.

### Other Cratis boundaries

- **Import result** (`cratis-chronicle-record-event`): inspect staged, committed and already-appended counts and indexed rejections. Reject mode commits nothing on validation failure; skip mode commits the valid remainder. A uniqueness race after validation can reject one event as the rest continues. Commit never rolls back, so a failed import can have committed events. Keyed events can report already appended on a rerun; unkeyed ones append again.
- **Observer wait after append** (`cratis-chronicle-record-event`): first confirm the append; then inspect success, failed partitions and any exposed timeout or outstanding observers. A wait can succeed trivially with no relevant observers, so assert the specific observer effect when it matters.
- **Reactor delivery** (`cratis-chronicle-react-to-fact`): throwing fails the partition without advancing past the event; returning normally acknowledges it. Recovery redelivers even to handlers that skip replay. Key each external call by stable delivery identity and operation label. Batch failures and deferrals are per partition; deferral does not count toward quarantine, and unsupported deferral fails the partition. Failure to append returned events fails handling.
- **Failed partitions** (`cratis-chronicle-inspect-observer`): distinguish resolved from unresolved, and quarantined after retry exhaustion. Missing quarantine information is unknown, not healthy.
- **Fast forward** (`cratis-chronicle-inspect-observer`): fast-forwarded and already at tail confirm the position now; replaying and unavailable do not. Accepted means a job will report the result later.
- **Arc command result** (`cratis-arc-invoke-command`): check authorization, validation and exceptions, as well as retryable and missing-handler outcomes. Preserve the failure result rather than replacing it with success. For append-to-command conversion (C#), see Arc command results in your language reference.
- **Cratis CLI exit codes**: `0` success, `1` not found, `2` connection error, `3` server error, `4` authentication, `5` validation, `6` changes pending, `7` drift, `8` inconclusive, `9` strict acceptance failed (publication may have completed), `10` unexpected error. A check with its own scale documents it. Gate on the code, not output text; `8` and `9` are not passes.

## How it is proven

- **The failure path was executed.** Name the planted defect and the observed result: the injected status, the removed input, the failed member, and what the operation did.
- **Counts appear on success.** The clean run reports how many subjects it attempted and how many succeeded; a bare "OK" cannot be told apart from a run over an empty set.
- **Exit codes carry the verdict.** The wrapped command's status propagates, and a new checker distinguishes clean, findings and could not run, with its codes documented.
- **The degraded signal is asserted, not just emitted.** A specification reads the delta or the degraded-mode field and fails when it is absent.
- **Siblings share one specification.** The specification that proves a constraint runs against every implementation of the interface, not only the one that enforces it.
- **The positive case stays.** Each planted failure has a matching clean case, so an operation that always fails cannot pass.
