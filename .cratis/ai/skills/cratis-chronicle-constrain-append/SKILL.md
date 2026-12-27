---
name: cratis-chronicle-constrain-append
description: Use when reserving or releasing a unique value, limiting an event to one occurrence per lifecycle, or closing and reopening a stream scope with domain events. Not for protecting a decision over previously read state (use cratis-chronicle-protect-decision) or manually completing or reopening a stream (use cratis-chronicle-record-event).
compatibility: A supported application client and access to the intended kernel.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-constrain-append/SKILL.md -->

# Enforce a rule during append

A lookup can tell a writer that a value is free; it cannot reserve it. A registered constraint makes the kernel check the append regardless of which client sends it. Claims are independent in each namespace and event sequence. A constraint cannot count events, compare a balance or enforce a rule across those boundaries.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

Read [operations](references/operations.md) when upgrading a kernel that holds unique claims, when a rule is added to or changed on a store that already holds events, when reading a reindex job's skipped-duplicates report, or when a rebuild keeps refusing appends.

## Default: reserve one property for one source

Names here are illustrative. Suppose a locker claims a pickup code until the locker is emptied.

1. Declare a named unique property on the code-assignment event. The locker identifier is the event source, **not** part of the unique value: different lockers must compete for the same code.
2. Declare the locker-emptied event as a remover of that name. Include both event types and their declarations in store registration before accepting writes.
3. In a disposable namespace, assign a code to one locker, then assign it to a second. Expect a named constraint violation on the second append and no new event for that locker. If both succeed, check registration, property mapping, sequence, namespace and scope before changing the rule.
4. Empty the first locker, then repeat the second assignment. It should succeed. Test contention against the actual storage provider, not just the happy path against an empty store.

## Capability catalog

- **Model-bound declaration:** keep a single field claim, once-only event or close marker with the event it governs when the model expresses the whole rule.
- **Dedicated definition:** use the builder when multiple event types participate or comparison, scope or message logic does not belong on the model.
- **Declaration only:** a definition describes the rule and does nothing else. It must not append events or run commands, its body has no branches, loops, variables or assignments, and each selector is a plain property access. The .NET analyzers catch the common breaches (an injected event log or command pipeline, those statement forms, a selector that is not a property chain), not every side effect, so a clean build is not proof.
- **Constraint name:** give related declarations one stable identity for grouping, release and diagnostics; keep unrelated rules separately named. Claims are indexed under this name, so renaming a rule starts a new, empty index until it is rebuilt.
- **Ordered composite key:** select multiple properties together when only the tuple must be unique; map other claiming events to the same tuple in the same order.
- **Multiple claiming events:** include every event that introduces or changes the value, even when its field has a different name. A claiming event whose constrained properties are all null (an empty string is a value) releases the owner's claim in the default per-source mode and changes nothing in per-value mode.
- **Case comparison:** opt into ignoring case when differently cased strings denote one value; use the same comparison for release.
- **One value per source:** by default reclaiming one's current value succeeds; replacing it frees the previous value.
- **Once per source is a type rule:** a unique property that carries the source's own identifier never rejects a second event on that source, because the owner re-claims its own value. To allow a fact once per source, use a unique event type.
- **Hashed claims:** the index stores a hash of the constrained value, not the value, so a rule may cover personal data. A hash is not encryption or anonymisation: predictable values can be guessed. Protect the event property separately and keep custom messages free of the value.
- **Retain per value:** when a source owns multiple identifiers, keep each until released. The owner can reclaim its own identifiers.
- **Source-wide removal:** declare each lifecycle event that should release the owner's claims in the matching scope. One removal event can release multiple named rules.
- **Value-specific removal:** map removal fields in tuple order when a retained identifier, rather than all the owner's identifiers, becomes free.
- **Unique event type:** when a fact may occur only once per source and scope, constrain its type instead of a field. A removal opens the next cycle. If the removal type is itself constrained, it must pass the rule first, so a stored claim can reject it before it releases anything. A removal that passes ends the current cycle for that source and scope, including one opened earlier in the same batch or just started by a competing writer, so two racing release-and-reclaim batches can both succeed. When a release must end only the cycle the caller saw, also guard that append with a concurrency scope for that source and scope, filtered to the constrained and removal event types. Its expected position must be the revision the caller saw or the tail captured before reading those events; a materialized read model can lag that tail and hide a reclaim. On the event log, a decision read whose model covers that source, scope and every claim and removal type can supply the guard instead (`cratis-chronicle-protect-decision`). A tail sampled at append time misses a reclaim that it already includes.
- **Mutually exclusive event types:** group alternatives under one occurrence rule when any one of them must exclude the others until release.
- **Source type:** partition by the appending source's type when different types may reuse a value or start independent cycles.
- **Stream type:** partition by stream type when the same claim may coexist in distinct kinds of stream.
- **Stream ID:** partition by stream identifier when each stream instance owns its own claim space; combine dimensions only if each should separate claims.
- **Sequence selection:** limit enforcement to named sequences, or just the event log, when other sequences must not check the rule. Unrestricted means every sequence, not one shared index. Merged selections form a union; an unrestricted declaration wins.
- **Static violation message:** use a template when callers need a domain-specific explanation; substitute violation detail keys rather than parsing the kernel's prose.
- **Message provider:** use a callback when the message must be computed. Check the SDK's callback timing and arguments before relying on violation details.
- **Closing event:** when *all* subsequent writes in a scope should stop, close it by event. Reads and replay remain available. Registration alone does not apply historical closures. Marking an event type as a tombstone closes nothing and rejects no later append.
- **Closure dimensions:** default to source ID, stream type and stream ID together; select source ID, source type, stream type or stream ID in combination to match the intended write boundary. Every closing and reopening append must supply each selected dimension, and a scope that resolves only to the default stream is refused.
- **Payload stream ID:** when the closing event names a different stream, take its ID from a required nonempty property; reopening events must carry the same property.
- **Reopening events:** allow named event types to lift this rule's closure for the exact scope; they cannot clear a manual closure or another rule's closure. To reopen, append a configured reopening event addressing the same scope. A manual scope reopen refuses a closure owned by a closing event (closed by event). Without reopening events, no append or manual reopen lifts it.
- **Shared close owner:** name several closing declarations alike to share a closure; their dimensions and stream-ID mapping must agree.
- **Registration and inspection:** discover or explicitly register definitions at store setup. Inspect the registered identity where available; prove enforcement with an append, not just a successful startup.
- **Violation result:** branch on constraint kind and name; use event type, sequence number and structured details for diagnosis. Property values may be sensitive. In a batch, occurrence and release follow call order; failed constraint validation rejects the whole append.
- **Unavailable index:** this refusal is not a business collision: none of the attempted new events were written. Back off and retry the unchanged request, preserving idempotency keys. The event and claim-index update are not crash-atomic, and renumbering after a duplicate sequence number does not revalidate the constraint.
- **Rule added or changed on stored events:** registering a new property rule, or one whose claiming or removal mapping, comparison, retention mode or scope changed or whose sequence selection grew, makes the kernel rebuild that index from history in each sequence that holds events and that the rule newly covers or whose index the change affects. Registering an unchanged rule rebuilds nothing, and a selection that only grew rebuilds only the newly covered sequences. Until the rebuild finishes, appends the rule governs get the unavailable-index refusal. History is not rejected: where sources already share a value, the earliest claimant keeps it; a later colliding claim that storage rejects is not written, and the reindex step's progress message counts those rejected writes per constraint. Read that message on the job's step and settle every duplicate in the domain with events (`references/operations.md`). An occurrence rule keeps no index; it judges the next append against the source's stored events as soon as it is registered. A closing rule ignores history until rebuilt.
- **Revised events:** revising a constrained event schedules a refold of its index from the revised position; revision is not validated against the rule, so it does not guarantee the source the revised value when another source already holds it. A retained per-value claim is released only when the revising source owns it and that event made it; one made by another event stays. If constrained events were revised on a kernel from before that behaviour, rebuild that rule's index once to release the stale claims (`references/operations.md`).
- **Operator rebuild:** when an index needs repair, request reindexing for the intended store, namespace, sequence and constraint names; an empty selection means all applicable indexed rules. Follow the job to completion. Rebuilding closure rules, unlike registering them, applies closing and reopening history. Verify contention afterward; duplicate values already in the index make storage fall back to a non-unique index, with only a logged warning, despite successful startup.
