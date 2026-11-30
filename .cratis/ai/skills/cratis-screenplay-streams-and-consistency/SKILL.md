---
name: cratis-screenplay-streams-and-consistency
description: Use when deciding what a Screenplay stream represents, which rules must hold under concurrent writes, or how a persisted event can change. Not for declaring a slice (use cratis-screenplay-declare-slice).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/SKILL.md -->

# Choose an identity and protect its decisions

Default to one business identity per stream. Keep related IDs in the payload only when a consumer needs them. For example, an enrollment stream answers “Is this member enrolled in this course?” A seat-limit change belongs to the course, even when both facts refer to it.

1. **List the writers.** Inspect every command, reaction and capture that writes the history. Give each identifier an identity sentence and each event a reason to belong. Use [stream patterns](references/stream-patterns.md) for the membership table, split criteria, fact granularity and lifecycle. For unresolved decisions, use the [interview](references/interview-batch.md); ask one missing question at a time. Record an unattended assumption as `ASSUMED` in model `documentation` and the ignored `STATE.md`.
2. **Place each rule at its authoritative decision point.** Fill the [invariant table](references/consistency-and-concurrency.md). Use validation for rules on inputs alone, a named constraint covering all writers for uniqueness, and `reads <View>` under root `command reads protected` for an admitted state-dependent rule. Never substitute caller assertions or unguarded view reads. If protection is unavailable, keep the rule visible as intent, mark it **NOT enforced** in the slice description, record the missing guarantee, race and intended mechanism in slice `documentation`, and assign an owner in `STATE.md`. Never weaken authorization, `pii` or `secret` to pass a tool.
3. **Specify a race, a retry and a duplicate for each rule.** For a lost reply, reuse the operation identity chosen before the first attempt. A `generated identifier` is fresh per accepted operation, not deduplication. Use `unique event` only for a genuinely once-only fact; use a value constraint for a claim across sources. See the [worked enrollment model](references/streams-example.md) for a competing claim, release and an explicitly unprotected rule. Use the [review questions](references/review-questions.md) to challenge the outcome.
4. **Separate identity from storage and views.** Use [Chronicle boundaries](references/chronicle-boundaries.md) for routing, tenancy, privacy and target guarantees, [stream ID rules](references/stream-id-rules.md) for typed route sources and [view keys](references/read-model-keys.md) when a view needs its own key. Keep `pii` and `secret` off identities; use surrogate IDs and protected payload. A narrowed caller-supplied concurrency scope and a strategy-issued scope behave differently on their first append; use the first-append check in the invariant reference rather than assuming either succeeded.

## Choose another path when the contract already exists

- **Choose event evolution when stored facts already exist.** Use [event evolution](references/evolution.md) and the [worked example](references/evolution-example.md) to distinguish a compatible generation, an identity-aware rename and a new meaning. A correction is a new fact, not an edit of history. Have the identity owner perform changes through [edit workspace](../cratis-screenplay-edit-workspace/SKILL.md). After baseline admission, use `newGeneration` for compatible payload changes. Verify that deployed readers and writers handle the same stored identity; a reference test does not prove replay compatibility.
- **Choose a boundary review when ownership or a cross-service contract is changing.** Use the [ownership and interface inventory](references/boundaries.md) and walk one interaction across each boundary. Keep modules, teams, streams and deployments distinct. For separately deployed services, use [one model per service](references/multi-service-models.md). An availability gate is not a consistency boundary; use `cratis-screenplay-availability` for audience rules.

## Verify

- Each identifier has a membership decision; each invariant names every writer and the enforcement or gap. Document changed contracts and their owners (or `ASSUMED`).
- Run `screenplay model --warnaserror` and `screenplay test model` from the application directory for executable models. Check the enrollment example in source mode and the evolution example in executable mode. For a recorded gap, report the expected binding refusal; do not turn it into a passing rule.
- Report parsing, binding, reference specifications, target admission and running tests separately. Test concurrent writes with the target store. Neither sequential model specifications nor Stage rendering proves runtime race safety, rollback across reactions, or replay compatibility.

Use [neighboring skills](references/neighbouring-skills.md) when the work is grammar, modeling automation, review or delivery rather than identity and consistency.
