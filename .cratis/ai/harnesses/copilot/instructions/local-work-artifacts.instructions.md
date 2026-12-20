---
applyTo: "**/.cratis/ai/rules/local-work-artifacts.*"
paths:
  - "**/.cratis/ai/rules/local-work-artifacts.*"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/local-work-artifacts.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Local AI work artifacts belong in `.ai-work/`

Plans, handovers, session notes, continuation prompts, status boards and scratch analyses are work records, not documentation.

- Create every work record under `.ai-work/` at the repository root, keep it ignored, and never commit or `git add -f` it, because CI's work-record gate rejects tracked records (also root all-caps Markdown, session files, and plan, design, report or status files outside documentation folders). Move such a file into `.ai-work/` in a dedicated commit; never rename it past the gate.
- Turn a follow-up that must outlive the session into a suggested GitHub issue with an `## Acceptance criteria` section, and land durable knowledge in the documentation through review.
- Land a real decision in `decisions/` (or the repository's documented decisions path) before discarding `.ai-work/`, because a handover never holds its only copy. Record shape: `cratis-engineering-decision-record` (profile `cratis/engineering/core`).
- Open a handover or session prompt with its repository, branch, expected `HEAD`, worktree paths and date. Before acting on one, compare them with `git rev-parse`, `git branch --show-current` and `git worktree list`; a mismatch means the prompt is stale, not that the work is lost, so never reset, recreate or discard because of it. Mechanism: `cratis-session-handoff` (profile `cratis/engineering/core`).
- Give each concurrent session its own worktree, because two sessions committing in one working tree corrupt each other's staging. Create it outside the repository tree (a sibling `../.worktrees/`, or `$HOME/.worktrees/<name>` under a read-only parent), because a nested worktree inherits the parent's `.globalconfig`.
- Clean up delivered worktrees with `.cratis/ai/hooks/scripts/cratis-cleanup-worktrees.sh` from the main checkout, never by hand or with `git branch -D` or `--force`, because it requires proof of delivery and keeps local-only work. After an authorized merge, run it and report any worktree it kept and why. Then update the main checkout only when it is clean and on the local default branch: run `git fetch origin`, and after it succeeds `git merge --ff-only origin/<default-branch>` with the remote ref named explicitly; otherwise leave the checkout as it is and say so. Pin a worktree with `git worktree lock`; say so in the handoff when a branch must outlive the task unmerged.
- Use one worktree per deliverable task and reuse an idle one before creating another. Build only the projects you changed; worktree build output can consume gigabytes. The cleanup script can reclaim idle build output; use `--no-reclaim` to keep it.
- Keep non-empty `.ai-work/` by default. After preserving needed records, pass `--include-work-records=<path>` only on a manual run for that exact worktree, because it waives only the record check for clean tracked files. Hooks never opt in; ignored or untracked records and all other safety checks still block removal as usual.
- Run `gitleaks dir <dir>` (or the repository's equivalent) and redact every finding before archiving, attaching or sharing anything from `.ai-work/`.
