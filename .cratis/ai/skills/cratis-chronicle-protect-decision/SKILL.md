---
name: cratis-chronicle-protect-decision
description: Use when a write depends on event-derived state and must be refused if a competing write changes that state (a dynamic consistency boundary, optimistic concurrency). Not for reserving a unique value across sources (use cratis-chronicle-constrain-append).
compatibility: An application client and kernel that support the required guarded append.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/SKILL.md -->

# Guard the facts that made the decision true

Two dispatchers can both see one free loading bay. A validator or an up-to-date view tells each what was true at the read; neither reserves the bay. A decision read pairs the folded state (including absence) with a guard over the history that could change it. The kernel checks that history when accepting the events, not when returning the view. Names here are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Choose the mechanism by rule shape

Take the first row that matches.

| The rule | Use | Not |
| --- | --- | --- |
| A value is unique, or something exists once | A constraint (`cratis-chronicle-constrain-append`) | An "exists?" read followed by an append; a decision read guards one key's history, not a value across sources |
| Depends on data that is not in events | Record the external fact as an event first, then decide on it | Presenting an outside lookup as a guarantee |
| A rare violation is acceptable, or the read is only a hint | No guard: append, and correct with a reactor that records a compensating fact | Any guard |
| The caller edited what it saw at a known position | An explicit scope built from the position the caller observed | A fresh tail sampled when the write arrives |
| One entity's current state (last unit, balance, count) | A decision read of that key | A stored view, or a validator over one |
| Two entities at once | One decision read per key, and one atomic append carrying the events for both | A guard on one side only, or two separate appends |
| A limit inside one stream of a source | A stream-scoped decision read | A whole-source read, when other streams' events must not conflict |

A stored or up-to-date view, a validator over such a view, a reactor, and a position that is never passed into a scope tell what was true earlier; none of them is a guard.

## Default: let the command owner commit the read and the write together

1. Identify every fact the rule uses. For a bay assignment, key the occupancy model by bay and include both assignment and release events. If the rule also limits assignments per carrier, guard that carrier's history too. All writers must route those facts consistently.
2. In the command owner's unit of work, acquire the admitted decision model for each key. Use the SDK's command binding when it can express the key; see the language reference. Reject a busy bay as a business refusal. A missing instance for a valid key can mean the bay is free; retain its guard. Failure to acquire the read is **not** evidence of absence.
3. Stage the resulting events in the same unit, store, namespace and sequence. Let the owner commit once and inspect its result before reporting success.
4. Test with two independent writers: pause after the first reads a free bay, let the second claim it, then resume. Expect a conflict and no event from the first. On confirmed conflict, start a new decision and evaluate the new state; resolve an unknown commit outcome before retrying.

## Capability catalog

### Acquiring the evidence

- **Admission** checks the local model shape without reading state; use it when selecting a decision model. It does not prove registration, runtime agreement or key validity.
- **Description** exposes the watched types and delivery requirements when diagnosing admission.
- **Source read** folds a finite set of event-log types for one source. Include removal types; a payload-keyed lookup, join, hierarchy the client does not admit or open-ended subscription cannot stand in for that history.
- **Reducer read** uses an admitted deterministic fold when the decision model is reduced rather than projected. Do not assume filters, injected dependencies or arbitrary generation delivery are reproducible.
- **Stream admission and read** narrow the fold and guard to one concrete routed stream; supply the required source, stream type, stream ID and, when declared, source type. An all-stream wildcard is not a single stream.
- **Per-stream declaration** binds a passive model to its declared source and stream when instances must never combine streams; use the stream read, not the key-only lookup.
- **Explicit participant** enrolls a read on a supplied unit when there is no ambient participant.
- **Detached read** returns state plus evidence for a chosen append; explicitly enroll the evidence or pass it to a guarded batch. A detached read by itself protects nothing.
- **Admission and runtime refusals** distinguish unsafe keys, unsupported shapes, definition disagreement, unsupported delivery or incomplete folds from a racing write. Fix the cause rather than falling back to a stored view.

### Expressing the append predicate explicitly

Choose an explicit scope instead of enrolled reads only when enrollment is unavailable and the scope covers the entire decision; if none covers it, send the intent to a service that can both decide and commit.

- **Observed position** rejects matching events later than the boundary used by the decision. It is an upper bound, not a count or an equality assertion. Never substitute a fresh tail sampled after deciding.
- **No matching event** asserts absence for a first write. Neither position zero nor disabling the check expresses absence.
- **Source ID / source type** restrict the guard to an identity or classification when those restrictions also applied to the read.
- **Stream type / stream ID** restrict the guard to the relevant stream dimensions; event source and stream identity are not interchangeable.
- **Event types** restrict the guard to the finite set affecting the decision; omitting a relevant type permits stale decisions.
- **Source-bound operations** reuse a scope for writes to the same source when the SDK offers that shorthand.
- **Batch scopes** carry checks for several dependencies on one append. Keep source labels and filters consistent; do not discard one of two conflicting guards to make the batch pass. Without idempotency keys, every active guard is checked against the state before the batch; if any fails, no event in the batch is appended. Unchecked scopes are skipped. A batch carrying idempotency keys keeps its guards on retry while events remain, but moves a guard on a label whose events were already appended to that label's durable tail, so a write in between goes unseen; a fully applied replay checks nothing. Do not use idempotency keys when the decision depends on such a guard.
- **Tail resolution / routing-derived scope** computes a boundary for the selected dimensions when constructing an optimistic write; a policy applied only at append time does not guard an earlier application read.
- **Declared dimensions:** where the SDK derives a scope from a registered declaration (see your language reference), a stream's declared concurrency dimensions replace its source's dimensions; they are not added to them. A stream that declares none uses the source's, so a stream cannot opt out; an append without a stream uses the source's. A declared set that omits the `EventSourceId` dimension spans every instance with that route. The scopes are asymmetric: an append scoped to the whole source checks events in all of its streams, but an append scoped to one stream does not check the others. Any derived guard covers only the window from tail lookup to append.
- **Strategy and first-append policy** choose derived, unchecked or custom behavior for writes without explicit scopes; verify whether an empty scope is checked before relying on a first-write race being detected.
- **No check** is for unconditional writes, never a fallback for a failed guard.
- **Revised and redacted history:** a revision or redaction rewrites existing events without appending one. No position moves, so a plain explicit scope does not notice it. The constraint indexes a revision affects are rebuilt from the changed content. Do not assume the same of redaction: a redacted closing or reopening event can leave existing closures as they were. Neither certifies that an earlier application read is still current. A decision read detects it only where the SDK and kernel carry a history-change marker: the C# client does when the kernel reports one, the Go client does not. Use a decision read when the rule must hold against changed history. The marker covers the whole event sequence, so an unrelated revision can also refuse the decision. Without it, pause the affected writers, let in-flight decisions finish, change the history, then resume with fresh reads.
- **Incomplete-explicit-scope switch** (C# only) decides whether an explicit scope that narrows history but carries no position expects absence or goes unchecked. Keep it expecting absence.
- **Route/stream-mismatch switch** (C# only) decides whether a definition-linked explicit scope may differ from the append's stream. Keep it strict; express a separate dependency as its own labelled guard.

### Owning and inspecting completion

- **Enforced command reads** can enroll injected validator and handler models automatically. Select the correct lookup key for each model; a display-only read must not drive acceptance. Measurement or a disabled mode does not enforce protection.
- **Protection mode** selects enforcing, measuring or off for a project, an assembly or a single command, where the SDK has modes; a deployment ceiling can lower it but never raise it. Only the enforcing mode guards.
- **Protected-decision opt-in** marks one command as owning protected reads when enforcement is not on for the whole project, or when the SDK enrolls per command.
- **Advisory-read marker** declares a read display-only so it is not enrolled; never use it on a read that drives acceptance or to get past a refusal.
- **Enrollment inspection** tells the owner whether it carries decision reads; it does not grant permission to complete the unit.
- **Commit or rollback as owner** keeps helpers from completing a protected decision early. Refuse immediate appends where supported so nested writes cannot escape the batch.
- **Read allowances and nested suspension** (C# only) let a custom host open a reasoned advisory or contributed read region under enforcement, and suspend inherited regions while it runs a nested invocation so the inner one cannot use its caller's allowance; disposal restores them without ending protection.
- **Strict unit lifecycle policy** (C# only) rejects staging during or after completion on every unit, not only enforced ones; use it when helpers might stage late.
- **Validate-only completion** checks the enrolled guards even without staged events where supported; do not report an unchecked no-op as validated.
- **Early request completion** obtains the owner's commit result before sending a response when middleware would otherwise complete too late.
- **Check-performed flag:** where the SDK reports it, an append result says whether concurrency checking ran. On a single append it means the scope was compared. An unchecked success (no scope, an explicit no-check, an unchecked first write, a skipped incomplete scope) otherwise looks like a passing check and proves nothing about contention. On a batch the flag is set only when every scope sent was checked, so unset can mean some were checked and others skipped. A batch carrying idempotency keys first drops the guards described under batch scopes. It then sets the flag when, on any append attempt it made, every remaining scope was checkable, even if that attempt failed its check and wrote nothing. Set therefore proves neither that events were written nor that every dependency was checked. Require the flag in contention tests and wherever correctness depends on the guard.
- **Conflict inspection** maps violated guards back to affected reads. Distinguish stale state from business refusals, constraints, infrastructure failures and unknown outcomes.
