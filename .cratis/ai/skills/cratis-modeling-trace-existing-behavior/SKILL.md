---
name: cratis-modeling-trace-existing-behavior
description: Use when an existing application with source or shipped evidence needs a candidate event model, or its behavior must be compared with an accepted baseline. Not for recovering candidate Screenplay intent from recordings (use cratis-screenplay-recover-intent).
---
<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/SKILL.md -->

# Trace one journey through existing code

Let the user choose a journey with a start and a result, such as a librarian registering an author and finding the name in the Authors list. Keep legacy intake read-only: report what you find without changing legacy code, data or model. Use synthetic values. No running target is required; do not inspect production by default. For a recording alone, recover intent from the recording (`cratis-screenplay-recover-intent` skill in `cratis/screenplay`).

## Choose the mode

- **Default: reconstruct current behavior.** Without an agreed baseline, trace the journey as implemented. Propose candidate slices and business facts separately from the implementation. Do not claim that anything changed since an earlier revision.
- **Choose baseline comparison when** an accepted description exists. Identify the accepted examples or the named model revision, its acceptance status and the code revision being inspected. Note any included uncommitted changes. Compare the same actor, inputs, address and outcome on each side. If the actual code change range is known, use it to focus inspection, then follow affected callers and consumers beyond the diff. A difference does not decide which side should change.
- **Choose black-box reconstruction when** only shipped artifacts or captured interface evidence are available. Use [black-box intake and rebuild replay](references/blackbox-intake.md).

On a later pass, [resume from a recorded evidence watermark](references/resuming-a-trace.md). Only when replacing the legacy system incrementally, use [side-car migration](references/side-car-migration.md).

## Follow the decision and its result

1. Start with the actor or trigger and the request contract. Follow the actual entry point through validation to the deciding handler. Trace a successful request and a meaningful refusal; if no refusal is known, mark the branch unresolved rather than inventing a rule.
2. Identify whose state changes, what the handler returns or writes, and how the result is persisted. For an event, separate the addressed event source from the payload. If the handler updates a row, say so: a proposed business fact is not an event the system emitted.
3. Follow the write to the reader. For a projection, trace both the row key and displayed values; follow the query to the visible result. Read existing specifications for the paths they actually exercise. A missing test is not a missing behavior.
4. Label each finding: **observed** (what a supplied run actually showed), **inferred from inspection** (what the wired implementation would do), **proposed fact** (candidate business meaning) or **unknown** (what would settle it). A screenshot of a row cannot identify its writer; static inspection does not establish that a request ran.

Stay within the authorized system and material. A reconstruction from public material is plausible, not proof of the private workflow. Inspect statically before proposing a run; a live write needs separate approval for the target and action. Do not bypass access controls to fill an evidence gap.

For ambiguous signals, enforcement points or a worked baseline comparison, use [compare evidence](references/compare-evidence.md).

If static inspection leaves a gap and the owner proposes a generator or captured traffic, [check what the recovery tool may run or disclose](references/recovery-inputs.md) first.

Take disputed intent to [timeline discovery](../cratis-modeling-discover-timeline/SKILL.md). Ask the requester, or their named decision owner, one batch of unresolved questions. If asked to proceed provisionally, state which outcomes remain unaccepted. Take confirmed changes to [slice design](../cratis-modeling-design-event-model/SKILL.md). Neither passing examples nor your judgment grant acceptance; an agreed example is not authorization to execute.
