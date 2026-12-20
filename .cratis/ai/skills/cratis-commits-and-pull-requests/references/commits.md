<!-- cratis-ai-managed: skills/cratis-commits-and-pull-requests/references/commits.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# How to write commits

## Contents

- Why history is never rewritten
- Forbidden commands and what to use instead
- Logical grouping
- Commit messages
- When to commit
- Staging discipline
- Before an authorized commit
- Before finishing delivery

Commits are the permanent record of how the codebase evolved. Each commit should tell a clear story: *what* changed and *why*. A reviewer reading `git log --oneline` should understand the arc of the work without opening any diffs.

History is append-only. Never rebase, squash, amend, or force-push; integrate branches with merge commits.

## Why history is never rewritten

**This is not stylistic.** A commit can exist as an object (`git cat-file -t <sha>` succeeds) while being absent from every branch *and* from the working tree, reachable only through `git reflog`, and only until `gc` runs. Work can be lost exactly this way: a branch checkout carries another session's commit away, the branch is deleted, and the file changes silently revert in the tree. Recovery from the reflog is luck, not process.

If a commit has gone missing, `git reflog` is the recovery tool: find the SHA, `git tag` it immediately so `gc` cannot take it, then `git cherry-pick` it back.

## Forbidden commands and what to use instead

| Wanted | Never | Use instead |
| --- | --- | --- |
| Bring the target branch in | `git rebase` (also `--onto`, `--autosquash`), plain `git pull` or `git pull --rebase` | `git fetch <target-remote> <target-branch>`, then `git merge --no-ff FETCH_HEAD` before fetching again |
| Land a pull request | `git merge --squash`, `gh pr merge --squash`, `gh pr merge --rebase` | `gh pr merge --merge` |
| Correct the last commit | `git commit --amend` | A new commit that fixes it |
| Undo a delivered change | `git reset --hard` on shared work, history filters such as `git filter-branch` or `git filter-repo` | `git revert <sha>` |
| Update a pushed branch | `git push --force`, `-f`, `--force-with-lease` | Push the new commits |
| Reclaim space or tidy | `git gc --prune=now`, `git reflog expire` | Leave the reflog; it is the recovery path |
| Remove a finished branch | `git branch -D`, or `git branch -d` while it holds unmerged commits | Keep the branch until its commits are merged; then delete it without force |
| Leave a branch that holds another session's unpushed commits | `git checkout` or `git switch` in that checkout | A separate `git worktree add <path> <branch>` |
| Work on two things at once | Switching one checkout back and forth | `git worktree add <path> <branch>` |

Fetch from the remote that owns the actual pull request base, not necessarily `origin`. Merge only after the fetch succeeds. If the fetched target is already an ancestor, Git has nothing to merge. A branch with a fix-up commit and a merge from the target is the correct result. If repository settings only allow squash merging, report that instead of working around it.

The Never column holds on every branch, including your own. Only the user asking for that specific command on that specific branch lifts it; a general request to tidy, fix or ship does not.

## Logical grouping

Every commit must be a **single logical unit of work**. Group related changes together; separate unrelated changes into distinct commits.

### What belongs in one commit

- A bug fix and the spec that proves it.
- A new file and the changes to existing files needed to integrate it (imports, registrations, wiring).
- A refactor that moves or renames code: only the mechanical transformation, nothing else.
- An interface change together with all implementation updates required to compile.

### What does NOT belong in one commit

- A bug fix mixed with an unrelated feature.
- Source code changes mixed with unrelated spec additions for a different area.
- Formatting or style cleanups bundled with behavioral changes.
- Multiple independent fixes or features squashed into a single commit.

### Deciding where to split

Ask: "If I needed to revert this commit, would I lose exactly one coherent change?" If reverting would undo two unrelated things, it should be two commits.

Common split points:

1. **Infrastructure / plumbing first**: interface additions, new types, or schema changes that later commits build on.
2. **Core logic second**: the behavioral change that uses the new infrastructure.
3. **Specs / tests third**: the specs that prove the behavioral change works. Specs may also be combined with the core logic commit when they are tightly coupled (for example a TDD red-green cycle or a bug fix with its regression test).
4. **Integration or wiring last**: connecting the new behavior to the rest of the system (DI registration, routing, UI hookup).

When a task produces both source fixes and new integration specs, prefer separate commits for the source changes and the specs, unless the specs are inseparable from the fix (for example a single bug fix plus its regression test).

## Commit messages

### Format

```text
<imperative summary of what this commit does>

<optional body: why the change was made, context, trade-offs>

<optional trailers, one Key: value per line>
```

- **Subject line**: imperative mood, present tense. Start with a verb: `Add`, `Fix`, `Remove`, `Rename`, `Extract`, `Update`, `Support`.
- **No period** at the end of the subject line.
- **72-character limit** on the subject line. If you cannot describe the change in 72 characters, the commit is probably too large: split it.
- **Body**: separated from the subject by a blank line. Explain *why*, not *what* (the diff shows the what). Use bullet points for multi-part changes.

### Good examples

The names in these examples are illustrative.

```text
Fix duplicate key crash when saving an existing customer

The store inserted every customer, which threw when the customer
already existed. Replace the insert with an upsert.
```

```text
Add CSV export for order reports

Accounting imports orders into a spreadsheet each month. Export the
filtered report as CSV, with one row per order line.
```

```text
Add specs for order export with an empty date range
```

### Bad examples

- `Fix stuff`: meaningless.
- `WIP`: never commit work-in-progress; stage and commit when the unit is complete.
- `Add files`: says nothing about what or why.
- `Fix bug and add new feature and update docs`: three unrelated things.
- `Changed OrderExport.cs`: describes a file, not a behavior.

### Trailers

Agent-authored commits end with `Agent: <provider>/<model>`. Add `Agent-Session: <harness>:<id>` when the harness exposes an opaque session ID; otherwise omit it rather than inventing one. A delegated worker may add `Orchestrator: <harness>:<id>`. `Co-Authored-By:` remains allowed.

Use opaque identifiers for agent attribution: a random session ID or prefix, or a public model ID. Never use local paths, host, user or worktree names, email addresses, URLs, prompt text or credentials as agent attribution values, because commits are public and permanent once pushed.

Keep issue references and closing keywords out of trailers, because keywords in commit messages can close issues at merge. Put the issue reference on the pull request bullet and use the hidden marker's optional `issue=` field for attribution.

```text
Add CSV export for order reports

Accounting imports orders into a spreadsheet each month.

Agent: example/model-1
Agent-Session: example-harness:3f9c2a71
```

## When to commit

- **After verifying the staged unit** as described under “Before an authorized commit”, with zero errors and zero warnings. If its tests built the same inputs in the required configuration, do not build them again.
- **Before starting a different kind of work**: about to switch from fixing a bug to adding a feature? Commit the bug fix first.
- **After completing specs for a change**: if the specs are a separate commit from the source change.
- **Never commit code that does not compile.** Every commit must be a buildable, working state of the codebase.

## Staging discipline

- Use `git add <specific files>` rather than `git add .` or `git add -A`. Only stage files that belong to the current logical unit.
- Review `git diff --cached` before committing to verify nothing unrelated was staged.
- If you realize mid-commit that unrelated changes are mixed in, unstage them and commit only the related subset.
- Keep AI work records in the ignored `.ai-work` folder. The policy guard catches tracked work records there, Pi runtime folders, session handovers and prompts, plan/design/report/status Markdown outside approved docs and templates, and non-allowlisted all-caps root Markdown. Do not stage local records under a different name to avoid the check.

Use separate worktrees for parallel changes. Merge related history; undo a delivered change with revert rather than reset or rewrite.

## Before an authorized commit

Run `git diff --name-only --cached`. Map each staged file to its owning project; include affected dependencies, build configuration, fixtures and generated inputs in the verification scope. Use the repository's local verification procedure for those inputs. If ownership is unclear, report the gap rather than running the whole repository. For rule-only or documentation-only commits, run applicable content, link or corpus checks.

The staged diff shows the index; project checks normally read the working tree. Run `git diff` over the verification inputs and account for untracked or ignored inputs the checks consume. If relevant files differ from the index, test the staged snapshot in an isolated worktree or make the working inputs match without discarding unrelated work. Reuse a pass only for unchanged inputs. A turn-end gate on the working tree does not replace verification of the staged snapshot.

## Before finishing delivery

For each intended commit, use `git merge-base --is-ancestor <sha> <delivery-ref>` and inspect the actual diff or affected files at that ref and in the branch's checkout. Verify the pushed head if pushed; after merge, verify the updated target as well. A reachable commit can still have lost its effect in a conflict resolution or later revert. Report any commit or intended change that is missing; do not declare it delivered.
