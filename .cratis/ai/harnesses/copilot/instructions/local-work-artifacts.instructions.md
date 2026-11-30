---
applyTo: "**/.cratis/ai/rules/local-work-artifacts.*"
paths:
  - "**/.cratis/ai/rules/local-work-artifacts.*"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/local-work-artifacts.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Local AI work artifacts belong in `.ai-work/` only

AI-assisted sessions produce working artifacts: plans, handover documents, session
notes, continuation prompts, status boards, TODO and scratch analyses, research
dumps, and similar coordination files. These are **work records, not documentation**.

- Create every such artifact inside **`.ai-work/`** at the repository root — never at
  the repository root itself, never under documentation folders, never anywhere else.
- `.ai-work/` is listed in `.gitignore` and must stay untracked. Never commit anything
  inside it, never `git add -f` anything inside it, and never remove the ignore entry.
- These artifacts must never enter git history or reach GitHub — not on any branch.
  If you find one tracked in git, move it into `.ai-work/` and remove it from
  tracking in a dedicated commit.
- A genuine follow-up that must survive the session is **not** a work record — suggest
  opening a GitHub issue for it so future work is tracked
  where everyone can see it, instead of leaving a planning file behind. A follow-up
  issue includes an `## Acceptance criteria` section of concrete, testable bullets.
- Knowledge that must outlive the session (real documentation, ADRs, operator
  guides) is written deliberately into the repository's documentation structure
  through normal review — not left behind as a work record.
- **A session prompt or handover states when it is valid.** A fresh-session prompt,
  continuation prompt or handover in `.ai-work/` opens with its preconditions: the
  repository, the branch, the expected `HEAD` commit, every worktree path it names,
  and the date it was written. Without them nothing tells a later session whether
  the prompt still describes reality.
- **Check the preconditions before acting on a prompt.** A session that starts from
  one compares them with `git rev-parse --show-toplevel`, `git rev-parse HEAD`,
  `git branch --show-current` and `git worktree list` first. A mismatch (a moved
  `HEAD`, a missing worktree, another branch) means **the prompt is stale — not
  that the work is lost.** Do not recreate
  a worktree, reset, or discard anything because of it; look at the branches, the
  reflog and the open pull requests for where the work is now, then update or
  replace the prompt.
- **A worktree is a work record too.** Create it outside the repository tree, for
  example in a sibling `../.worktrees/` directory. A nested worktree inherits the
  parent's `.globalconfig` (.NET `MultipleGlobalAnalyzerKeys` errors or changed analyzer
  severities). In a container whose checkout is the workspace root with a read-only
  parent, use `$HOME/.worktrees/<name>`. **Delivered work is cleaned up by
  `.cratis/ai/hooks/scripts/cratis-cleanup-worktrees.sh`, not by memory:** run it from the
  main checkout when a PR merges or you finish a task (the installed hooks also run it). It
  removes a worktree and its branch only on evidence the work reached the default branch —
  pushed is not merged — and never forces. It keeps worktrees with non-empty `.ai-work/`
  directories; manual `--include-work-records=<path>` lifts that for that worktree only;
  hooks never opt in. Ignored or untracked files, a live process using it, or a failed holder
  check keep a worktree. `git worktree lock <path>` pins one: locked worktrees are always kept.
  A worktree costs its build output (gigabytes of `bin/obj`, `node_modules`): one per deliverable task,
  reuse idle ones, build only what you changed. The script also deletes idle worktrees' build output
  (`--no-reclaim` opts out). Do not hand-remove worktrees
  or `git branch -D` a delivered branch when the script can; `gh pr merge --delete-branch`
  inside a worktree leaves the worktree and branch behind. If the branch must outlive the task
  unmerged, leave the worktree and say so in the handoff. Never `--force` a removal; a
  refusal means look. Cleanup keeps local-only work (unpushed commits, stashes, dirty
  worktrees) and records branch refs and SHAs before and after.
- **Scan for secrets before archiving or sharing.** Before anything from `.ai-work/` is archived,
  attached or shared, run `gitleaks detect --no-git --source <dir>` (or the repository's equivalent)
  and redact every finding.
- **A decision log is not a work record.** A decision — a durable choice with a
  decider and a date — is documentation: it lives in **`decisions/`** (or the
  repository's documented decisions folder, such as `.cratis/ai.json` `process.decisions.path`) and is reviewed like any other
  documentation. A handover may summarize decisions; it never holds the only
  copy. If a session produced a real decision, land the record in `decisions/`
  before the session's `.ai-work/` files are discarded.
- The record's shape (front matter, status and stage values, supersession
  pointers) is defined by **cratis-engineering-decision-record** when it is
  installed; otherwise use the repository's existing decisions folder and keep
  decider and date explicit.
