---
applyTo: "**/*.sh,**/*.ps1,**/scripts/**,**/.github/workflows/**,**/.cratis/ai/hooks/**"
paths:
  - "**/*.sh"
  - "**/*.ps1"
  - "**/scripts/**"
  - "**/.github/workflows/**"
  - "**/.cratis/ai/hooks/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/guards-and-fuses.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Guards, scans and fuses

Applies when authoring a scanner, guard, allowlist or checker, or when running a pass over a computed set of subjects rather than targets the request named. A guard that cannot fail turns "nobody looked" into a green check.

- Fail a scan whose population is unexpectedly empty, and report the subject count on success, because "checked 0, found 0" is not "checked 412, found 0".
- Treat a pattern that matches nothing as broken until a planted violation proves it matches (the `--self-test` in `exit-codes-and-wrappers`).
- Record each allowlist entry's reason and what ends it, and give it a sibling check that fails once the entry is unnecessary, so the list shrinks; prefer an expiry to a permanent exemption.
- In a bulk, history-rewriting, cross-repository or otherwise irreversible pass, whether or not anyone is watching:
  - Refuse to proceed when no candidates were found at all, which differs from candidates that none qualified.
  - Stop at a per-pass fuse on the number of subjects instead of silently trimming the work.
  - Preserve what recovery needs (a backup ref, a copy under `.ai-work/keep/`, the target list) before an irreversible effect; stop if nothing can be preserved and the request did not name the targets.
  - Re-read preconditions before each mutation and stop when drift invalidates the authorized scope or recovery.
  - Show the dry-run target list when targets were not already established, act once the user answers, and do not ask again for the same reviewed targets or keep receipts of the list.
- Make a deploy gate ask the system of record whether it would accept the release, never infer acceptance from a diff or repair the target from one, because only the target knows what it already holds. For Chronicle event types, call the kernel's read-only `CheckEventTypeRegistrations`.

Reporting success after partial or unknown failure: `cratis-engineering-effect-boundaries` (profile `cratis/engineering/core`).
