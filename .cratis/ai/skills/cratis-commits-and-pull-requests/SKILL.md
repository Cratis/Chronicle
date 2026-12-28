---
name: cratis-commits-and-pull-requests
description: Use before staging changes, writing a commit message, writing or checking a pull request description, or choosing a release label. Not for preparing a platform release PR (use cratis-platform-prepare-release-pr).
license: LICENSE
compatibility: Requires Git. Checking a pull request also needs Node and an authenticated GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-commits-and-pull-requests/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Commits and pull requests

## Contents

- What this governs
- When to use something else
- How the checks behave
- Default path
- Capability catalog
- References

## What this governs

Keep history append-only and each commit buildable and independently revertible. Rewriting can leave a commit reachable only through the reflog until garbage collection.

Treat the pull request body as consumer-facing notes and its label as release intent. Policy opt-in does not enable publication. With `cratis/release-action`, a single-PR release uses the body after stripping closed HTML comments outside code; a batch can combine bodies.

Without Cratis release policy, follow the repository's own template, labels and issue-closing process; the commit rules still apply. This workflow has no application SDK surface or language references.

Loading this skill grants no permission to commit, push, publish, merge or change issues.

## When to use something else

- Release title, intent and note for a platform release, or why a merged change is still pending: `cratis-platform-prepare-release-pr`.
- Release notes, migration guidance or announcements beyond one pull request, or repairing published notes: `cratis-release-notes`.
- Folding several finished branches into one release candidate: `cratis-engineering-release-trains`.
- Waiting for or diagnosing the CI run of a pushed head: `cratis-engineering-ci-gates`.
- Pushing for delivery, or opening, editing or merging a pull request, in a repository whose own rules declare its workflow governed by Cratis Direct: `cratis-engineering-work-in-direct` (in `cratis/engineering/core`) replaces every `gh`, `git fetch`, `git pull` and `git push` step here, because Direct opens and tracks that pull request and Git is local only there. Commit rules still apply.

## How the checks behave

Check the repository's triggers and required checks. Common policy triggers are opening, editing, reopening, synchronizing, labeling, unlabeling and marking ready; some callers also run on pushes. Policy prefers live pull request metadata and falls back to the triggering event if the read fails.

| Check | Fails when | Otherwise |
| --- | --- | --- |
| Release intent, when enabled for pull requests into `main` | no release label or more than one | passes |
| Release notes, for pull requests into the default branch | the body breaks the contract with `major`, `minor` or `patch`; if the called workflow supports traces, a malformed or required-but-missing trace fails even without a version label | ordinary violations warn without a version label; `no-release` may omit a change list |
| Work records | tracked local artifacts, or the guard could not run | passes |
| Release-note drift | never | warns about mismatches with the diff or publishing workflow |

Some called policies wait briefly on an unlabeled, non-Dependabot opening into `main` with intent checking enabled. Do not rely on the grace period. Dependabot skips notes and drift and passes CI's intent check, but still gets work-record checks.

The local checker is a **partial preflight**: it checks for exactly one intent itself, runs the notes and drift programs, and treats ordinary `no-release` body warnings other than missing notes as errors. It forwards only literal agent-trace inputs, does not run the CI intent or work-record programs, and establishes no required check on GitHub.

With `cratis/release-action`, inspect the decision, then confirm the release and required artifacts for the intended commit. The main step emits intent; the post step, or `finalize` under `defer-release`, creates the GitHub release; the caller publishes artifacts. Neither a decision nor a green policy run proves publication or issue closure:

| Outcome | Meaning |
| --- | --- |
| `release` | Proceed with a stable release |
| `prerelease` | Proceed with prerelease publication; a PR prerelease has no GitHub release |
| `no-release` | Deliberately skip publication |
| `no-label` | No applicable release intent; investigate if a release was expected |
| `error` | No publication decision, for example conflicting intent or a version calculation failure; the caller may fail the run on this reason |
| `dependabot` | Skip a Dependabot change |
| `not-merged` | Skip a pull request closed without merging |
| `no-pull-request` | No merged pull request for the commit in single-PR mode |
| `already-released` | A release already exists for this commit; check artifact delivery separately |
| `batched` | Wait for the window, or a pending `major` is holding a hotfix batch |
| `nothing-pending` | No eligible changes to release in the range |
| `no-prerelease-version` | Expected for an open, non-draft pull request whose head and base branches are not named after a version; nothing publishes. A version-named head or base branch sets the prerelease version (`cratis-platform-prepare-release-pr`); otherwise a draft gets `<latest release>-pr<number>.<short sha>`, with the latest release read at run time. A pull request event run uses the draft state and head SHA recorded in that event, so a re-run misses a later push or draft change; that needs a new event such as `synchronize`. A branch `push` run does not produce it |
| `placeholder-version` | Manual trigger with only the placeholder and no release decision |

For label repair and concurrent-tag retries, read [Release labels and publication](references/pr-labels-and-release.md). Route batched or partial publication recovery to `cratis-release-notes`.

## Default path

An authorized ship or land request runs this path through exact-head checks and merge without pausing between steps unless delivery policy or a review hold requires it.

1. Read the diff; stage named paths for one logical, buildable unit and review `git diff --cached`. Before running affected checks, make the working-tree inputs match the index, including affected dependencies, build inputs and fixtures. Commit with an imperative subject only when exactly those inputs passed.
2. If authorized to deliver and the repository's rules do not declare its workflow governed by Cratis Direct (if they do, stop here and use `cratis-engineering-work-in-direct`), check for an open train in the target repository first. Join it through `cratis-engineering-release-trains` instead of opening a competing pull request; only a documented train exception allows a split. The orchestrator owns opening the verified train.
3. Fetch the actual target with `git fetch <target-remote> <target-branch>`. On success, run `git merge --no-ff FETCH_HEAD` before another fetch. Run applicable local gates on the final state; push only the verified state, when authorized.
4. In the ignored `.ai-work` folder, write `pr-body.md` and `pr-notes.md` before submitting; use their literal paths for `<pr-body>` and `<review-notes>`. Choose one label by consumer impact. Where Cratis policy applies, run `node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --body-file <pr-body> --label <label> --strict` from the root; pass `--base <branch>` for a non-default target. Exit `0` passes preflight, not CI.
5. The orchestrator opens once with `gh pr create --title "<title>" --body-file <pr-body> --label <label> --assignee @me`; pass `--base <branch>` if needed. Immediately post `gh pr comment <number> --body-file <review-notes>`, even for `no-release`.
6. Before merging, require every applicable check on the exact pushed head, not just policy. Use `cratis-orchestration-merge-gates` for final authorization, review, exact-head and queue checks; never submit a `major` for merge or queue. Stop at the authorized boundary.
7. Before finishing, verify the branch still reaches the intended commits and its checkout contains their changes. Verify on the pushed head and updated target as applicable. Reachability alone misses conflict-resolution losses and later reverts.

## Capability catalog

Example names are illustrative.

### History operations

- `git fetch <target-remote> <target-branch>` — update the target snapshot before integration.
- `git merge --no-ff FETCH_HEAD` — integrate that snapshot with a merge commit if it brings new history; never use plain `git pull`.
- A new commit — correct the previous commit; never amend.
- `git revert <sha>` — undo a change that has been delivered or shared.
- `git push` of new commits — update a pushed branch; never force.
- `gh pr merge --merge` — land a pull request when authorized, never in a repository whose rules declare its workflow governed by Cratis Direct; if the repository only allows squash merging, report it instead of working around it.
- `git worktree add <path> <branch>` — work on two things at once, outside the repository tree, instead of switching one checkout.
- `git merge-base --is-ancestor <sha> <delivery-ref>` and inspect the ref's content — confirm each commit and its intended effect survived.
- `git reflog`, then `git tag` and `git cherry-pick` — recover a commit missing from the branch; tag it first if otherwise unreachable.
- Never: `git rebase` (also `--onto`, `--autosquash`, `git pull --rebase`), squash or rebase merges, `git commit --amend`, `git push --force` or `--force-with-lease`, `git reset --hard` on shared work, history filters, `git gc --prune=now`, `git reflog expire`.

### Commits

- One logical unit — a fix with its spec, a new file with its wiring, a mechanical rename alone, an interface change with every implementation it forces.
- Split test — if reverting the commit would undo two unrelated things, make it two commits; order plumbing, then logic, then specs, then wiring when they separate cleanly.
- Subject — imperative, present tense, starts with a verb, at most 72 characters, no trailing period; a subject that does not fit means the commit is too large.
- Body — after a blank line, explains why rather than what; bullets for multi-part changes.
- Trailers — agent-authored commits end with `Agent:` and, when the harness exposes one, `Agent-Session:` holding opaque ids only; see [references/commits.md](references/commits.md).
- Never committed — work in progress, code that does not compile, `WIP` or `Fix stuff` subjects, AI work records.
- Staging — `git add <paths>` for the current unit only, never `git add .` or `-A`; read `git diff --cached` before committing.
- Verification — check the affected projects and dependencies against the staged inputs; reuse a pass only for unchanged inputs; documentation-only commits run applicable content and link checks.

### Description and issue references

Applies where the body is intended as release notes or checked by Cratis policy.

Before writing, checking or repairing a description, read [the pull request contract](references/pr-contract.md). It holds every label, section, issue-reference and keyword rule the policy check enforces.

[Description rules](references/pr-description.md) explain them with examples.

### Release labels

These are the default meanings. The Cratis Go SDKs label a breaking change `minor` until a maintainer raises their major ceiling; see [Release labels and publication](references/pr-labels-and-release.md).

- `major` — something a consumer compiles against, runs or relies on breaks; needs a human's explicit confirmation of that release and a human merge, every time.
- `minor` — a new capability a consumer can adopt; nothing existing changes.
- `patch` — a fix or internal change with identical contracts.
- `no-release` — nothing a consumer compiles against, runs or observes changes, such as documentation, CI, tooling or spec-only work; still passes every required check.
- Swap the release label in one `gh pr edit --remove-label <old> --add-label <new>`; the contract requires exactly one.
- `hotfix` — in batch mode only, bypasses the window for all eligible pending changes; add beside an intent label. While the pending batch holds both a hotfix and a `major`, automatic publication stops: the hotfix's own merge run fails with `error` naming the major pull request, and other automatic runs warn and stay `batched`. A retry re-evaluates the batch and can end differently, for example `nothing-pending`. A manual Publish run with an empty or `0.0.0` version skips the window and this hold, not the other batch checks.
- Batched release — nets only recognized reverts of earlier pull requests in the batch, and excludes `no-release` and Dependabot before considering hotfix; highest intent wins; an unlabeled change adds notes but no bump, with a warning naming it (if no pending change has an intent, the reason is `no-label` and the batch stays pending); multiple descriptions combine by summary and section while keeping whole bullets and issue references.
- Cratis AI corpus — installed guidance is the product: `patch` corrects guidance, `minor` adds guidance or a required step, `no-release` covers tests, evaluations and CI; a release that changes hooks tells consumers to run `cratis ai update`.

### Local checker

Run `node .cratis/ai/hooks/scripts/cratis-check-pr.mjs` from the repository root:

- `--body-file <path>` — the draft to check; required unless `--pr` names an existing pull request.
- `--label <name>` — the proposed release labels, repeated or comma-separated; replaces the live labels.
- `--pr <selector>` — pass a number, URL or branch to `gh pr view` for live metadata; use `--pr ""` for the current branch without a repository override.
- `--add-label <name>` — model adding a label before submission.
- `--remove-label <name>` — model removing a label before submission.
- `--base <branch>` — the target branch when it is not the default branch.
- `--repo <owner/name>` — check against another repository than the checkout's.
- `--strict` — fail on warnings, including drift and bundled or cached rule fallback; use before submitting.
- Exit `0` — preflight passed under the rules used; without strict mode it may include warnings.
- Exit `1` — preflight failed, including invalid input or a strict warning.
- Exit `3` — unchecked: required rules were unavailable and no usable fallback existed.
- Rule lookup — fetch from the repository's policy caller; on failure a floating ref can use bundled rules, while a fixed ref generally needs its matching cached rules. The checker refuses a Cratis target with no recognized caller.

### Shell guard

With a policy caller, the installed shell guard runs the partial preflight on literal `gh pr create` and `gh pr edit` commands:

- An inline `--body` or `-b` is refused; pass `--body-file` or `-F`.
- A command that writes the body file and submits it in one invocation is refused, because the guard reads the file before the command runs.
- `--label`, `--add-label` and `--remove-label` are applied to the live labels, and exactly one release label must result.
- A label-only edit is checked against the current body.
- Values of `--body-file`, `--label`, `--base` and `--repo` must be literal: stdin (`-`), variables and command substitutions are refused, as are a `cd` to a non-literal directory and any global option other than `-R`/`--repo` before `pr`.
- If neither live nor fallback rules are available, or Node is missing, it warns and allows; treat that as unchecked.

### Delivery authority

- A ship or land request authorizes the delivery chain only as far as repository policy permits; a commit-only or pull-request-only request stops there; review holds, release trains and explicit no-merge instructions win.
- Open no draft, placeholder or work-in-progress pull requests; open one when the checks pass for its inputs.
- One open release train per repository: route finished changes to the existing train first. `cratis-engineering-release-trains` owns split criteria for a named major, a security fix authorized in writing, or an accepted outsider issue; otherwise wait for a later train.
- A release label grants no authority; an agent never merges a `major`.

## References

- Read [references/pr-contract.md](references/pr-contract.md) before writing, checking or repairing a description or setting a release label.
- Read [references/commits.md](references/commits.md) when choosing commit boundaries, writing a message, staging, deciding when to commit, or tempted to rewrite history.
- Read [references/pr-description.md](references/pr-description.md) when writing or repairing a description, placing issue references, or keeping the notes true to the diff.
- Read [references/pr-labels-and-release.md](references/pr-labels-and-release.md) when choosing or changing the release label, handling a `major`, or grouping work into one pull request.
- Read [references/workflow-inputs.md](references/workflow-inputs.md) when maintaining a policy caller or publication workflow and choosing its inputs or reading its outputs.
