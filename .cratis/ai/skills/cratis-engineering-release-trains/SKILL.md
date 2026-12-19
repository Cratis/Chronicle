---
name: cratis-engineering-release-trains
description: Use when shipping finished work from a repository - assembling finished branches (even one) into one release candidate, folding superseded pull requests into it, evicting a failing item, or checking the assembled ship bar before merging it. Not for waiting on or diagnosing its exact CI run (use cratis-engineering-ci-gates), and not for choosing the release label or writing the release note (use cratis-platform-prepare-release-pr).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-engineering-release-trains/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Ship one assembled release candidate

## Contents

- How a release train works
- When to use this skill
- Default path
- Ship bar
- Capability catalog
- Done when
- What breaks

## How a release train works

A **candidate**, or train, is one branch that assembles the deliveries meant to
ship together. It gets the repository's one pull request; item branches get
none. Even a single item ships as a train. A repository includes its main
checkout and all its worktrees, so their concurrent work belongs to one train,
not to separate releases merely because it sits on separate branches. One
person or session assembles the candidate.

What happens at runtime that makes the train the unit:

- **One candidate proves the work together.** Pushes can trigger checks on
  shared runners. A pull request per item multiplies those runs on code states
  that will not ship independently.
- **Merge, batch entry and publication are separate.** Check the repository's
  release events, target branch, changed-path filters and job conditions. An
  eligible merge with one bump label (`major`, `minor` or `patch` by default)
  can trigger a stable release or enter a pending batch; several trains can
  share one release. `no-release` is a decision not to publish. An unmerged
  close does not produce a stable release through `cratis/release-action`.
  The action uses the pull request body for notes; with issue closing enabled
  and `issues: write`, a published bullet ending in `(#n)` closes the
  same-repository issue. Prose and cross-repository references do not.
- **Prereleases depend on the workflow, not just the draft flag.** A PR event
  can run checks without running the release job. A prerelease workflow may
  require eligible paths and a same-repository head. If it invokes
  `cratis/release-action`, a version-named head, or failing that a version-named
  base, can publish prereleases even after the PR is marked ready; without
  either, only a draft is eligible. Use a content-named branch, the default
  base and a ready PR. Inspect the actual publication conditions before opening
  or updating it.
- **Skip tokens silence checks.** GitHub skips affected `push` and
  `pull_request` workflows on `[skip ci]`, `[ci skip]`, `[no ci]`,
  `[skip actions]`, `[actions skip]` or the `skip-checks:true` / `skip-checks: true`
  trailer in the triggering commit message. Required checks can stay pending.
  A merge message can include the PR title or body; a token copied into it can
  skip main's push-triggered checks and publication.

## When to use this skill

Use it to decide what ships together, assemble and cut the candidate, fold
superseded pull requests, evict a failing item, apply the ship bar and merge.
Hand off the neighboring work:

- A repository whose own rules declare its workflow governed by Cratis Direct:
  [work in Direct](../cratis-engineering-work-in-direct/SKILL.md)
  replaces the GitHub and remote Git steps here (`gh`, `git fetch`, `git pull`, `git push`),
  because Direct opens and tracks the pull requests there and, where its
  release trains are turned on, batches them itself. Do not assemble a
  candidate branch yourself.
- Choosing and running gates, and waiting for, diagnosing, rerunning or
  cancelling a run: `cratis-engineering-ci-gates`.
- Pull request title, release label and release notes:
  `cratis-platform-prepare-release-pr`. The description contract, the installed
  pull request checker and the required `policy / verify` check:
  `cratis-commits-and-pull-requests`.
- Proving that a fold or a re-land dropped nothing:
  `cratis-engineering-consolidation-guard`.
- Certifying items, the glue review and the review log:
  `cratis-engineering-review-rounds`.
- Serial merge turns across parallel lanes: `cratis-orchestration-merge-gates`.
- Proving against unreleased upstream packages, including a cross-repository
  train stamp: `cratis-engineering-local-cross-repo-verification`.
- Issue disposition after merge: `cratis-engineering-issue-hygiene`.
- A release that published wrongly: `cratis-release-notes`.

**Authority.** A user's ship request authorizes its ordinary shipping steps;
loading this skill does not turn an implementation-only request into shipping.
Without that request, prepare the grouping and report the proposed next action.
An orchestrator opens the one pull request; a sub-agent delivers a verified
branch and does not open or push to a pull request unless the request says so.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.
This Git/GitHub workflow does not use an application SDK or need language references.

## Default path

Names such as `release-candidate`, `delivery-a`, `delivery-b` and items A, B and
C are illustrative. Read [candidate assembly](references/candidate-assembly.md)
before joining an open train, splitting off a second train, folding a pull
request, basing work on an unmerged candidate or evicting an item.

1. **Inventory the repository.** Read-only:

   ```bash
   git worktree list
   gh pr list --json number,headRefName,title,author,isDraft,labels
   ```

   Done: you can name each ready delivery (locally verified, item head certified
   in the review log) and any open train. Leave out items blocked on a design
   decision, consumer proof or another repository. Never edit another session's
   checkout or include its uncommitted work.

2. **Choose and assemble the candidate.** Join an open train that still accepts
   deliveries; if it is sealed, stage the next train locally unless a split
   exception applies. Otherwise start from freshly fetched main. Check each
   delivery's ancestry against the approved item set before merging it (see
   Verify delivery ancestry and scope in candidate assembly). Hold work based
   on an unmerged candidate until its prerequisite lands on main.

   ```bash
   git fetch origin && git switch -c release-candidate origin/main
   ```

   For a new candidate, choose a free, content-based branch name. Only after
   the branch is ready and the ancestry is checked, merge each
   certified head with `git merge --no-ff <delivery>` (for example `delivery-a`,
   then `delivery-b`). On conflict, `git merge --abort` and return the item to
   its owner. Done: one first-parent merge per item and the complete assembled
   diff matches the approved scope, with no imported prerequisite. The merge
   count alone is not proof.

3. **Cut.** Freeze the item list; a train holds at most about ten items. After
   the cut nothing joins; late deliveries ride the next train.

4. **Gate and review the assembled head.** Run the repository's exact assembled
   gate (`cratis-engineering-ci-gates`) and the glue review
   (`cratis-engineering-review-rounds`): merge resolutions and fix-ups since the
   recreated merge of the certified item heads. Done: the gate exits 0 for this
   head, the review log shows every item certified and the glue review passed.
   Record the tested SHA with `git rev-parse HEAD`.

5. **Prepare the release decision and check the ship bar.** Derive the title,
   release intent and note from the assembled diff with
   `cratis-platform-prepare-release-pr`. Keep the proposed body file in the
   ignored `.ai-work` folder and run the installed pull request checker with
   the proposed intent. Before pushing, use the proposed title, body and label,
   and read the delivered issues and any existing PR discussions. A new PR is
   not a prerequisite. If evidence is missing, stop and report it.

6. **Push once and open the pull request once.** Reuse the train PR if it
   exists. Verify that the local head is still the tested SHA and that both
   `origin` and `gh` target the intended repository. On the first push, open
   a ready PR only after the push succeeds. Before creating it, confirm that
   `gh` selects the candidate head and default base; specify them explicitly
   if it would select different branches. Replace `<pr-body>` with the checked
   file's path. Add the hotfix label only for the urgent batch exception.

   ```bash
   git push -u origin release-candidate &&
     gh pr create --title "<title>" --body-file "<pr-body>" --label "<release-label>" --assignee @me
   ```

   Done: reread the actual PR; its head is the tested SHA, its title, body,
   base and label match the decision, it is ready and assigned to the assembler.
   Record the cut in a reviewer comment, not in the release note.

7. **Wait without nudging.** Wait with `cratis-engineering-ci-gates`; never
   enable auto-merge. Evict an attributable failure with any included
   dependents (see Evict, don't hold in candidate assembly). Batch corrections,
   rerun the required gates and push once. After joining, folding or evicting,
   recalculate intent from the resulting diff and recheck the edited body and
   label. If checks outlast the session, hand off the candidate, tested SHA,
   PR, pending checks and next steps with `cratis-session-handoff`.

8. **Run the final merge gate.** Use the [final merge gate](references/final-merge-gate.md)
   for direct and queued trains; in parallel delivery also obtain the merge
   turn from `cratis-orchestration-merge-gates`. Stop if a check is pending,
   failed or unproved. A `major` goes to a human before any merge or queue
   write. Done: GitHub reports `MERGED` with a merge commit, not just queued.

9. **Finish.** Report merge, pending batch and confirmed publication separately.
   For issues use `cratis-engineering-issue-hygiene`; leave delivered issues
   with release markers to publication when the workflow closes them. Explain
   an expected or unexpected non-release with `cratis-platform-prepare-release-pr`;
   repair a wrong release with `cratis-release-notes`. Run the worktree cleanup
   from the `local-work-artifacts` rule (all profiles) from the main checkout,
   then cut the next train.

## Ship bar

Check all six against the proposal before pushing and against the current PR
before merging. The tested SHA binds the code, not the title, body or labels.

1. **Cause and design understood.** The change solves the named problem using
   established conventions. Product questions are resolved, not guessed.
2. **Behavior proved.** Changed behavior has specifications, or an explicit
   reason why they do not apply. The assembled local gate is green. Required
   integration coverage follows repository policy and must pass before merge;
   name anything that cannot run locally rather than calling it a local pass.
3. **Reviewed.** Each item head is certified in the review log, and the train's
   glue review (merge resolutions, fix-ups, main-merge conflict resolutions)
   finished without Blockers or missing required evidence. A whole-change review
   is needed only for an item without a review-log entry.
4. **Release decision settled.** Check the title, body and exactly one intent
   label against the delivered diff. Two intent labels release nothing. An
   agent may prepare a `major` PR but cannot merge or enqueue it; a human
   confirms the decision and performs the merge or queue submission.
5. **Conversation reread.** Before pushing, read each delivered issue and any
   existing PR discussions, including those on deliveries being folded. After
   creation inspect the actual train PR; reread it and the delivered issues
   immediately before merging. Resolve unanswered objections; green is not consent.
6. **Main overlap checked.** Use Main overlap in the final merge gate to
   intersect both NUL-delimited changed-path sets since the merge base, with
   rename detection disabled. Stop on fetch or diff errors. If paths overlap,
   merge main into the candidate, glue-review and rerun the required gates on
   the new head before pushing and getting fresh CI.

## Capability catalog

Reading needs no authority. Every write needs an authorized shipping scope.

### Inspect

| What | Command | When |
| --- | --- | --- |
| Worktrees of the repository | `git worktree list` | Before choosing items |
| Open pull requests and trains | `gh pr list --json number,headRefName,title,author,isDraft,labels` | Before choosing; to find an open train |
| Identify item merges | `git log --first-parent --merges --oneline origin/main..HEAD` | After assembly, before the cut or eviction; count is not scope proof |
| Verify ancestry and diff | `git merge-base --is-ancestor`, `git log`, `git diff` | Before adding a delivery and after assembly or correction |
| Tested head | `git rev-parse HEAD` | Record the certified assembled commit |
| Actual PR metadata | `gh pr view <pr> --json headRefOid,baseRefName,title,body,labels,isDraft,assignees` | After creation or edit and before merging |
| Conversation | `gh pr view <pr> --comments`, `gh issue view <n> --comments` | For existing PRs and delivered issues before pushing; reread before merge |
| Main overlap | `git fetch`, `git merge-base`, `git diff --no-renames --name-only -z` | Before push and merge; intersect exact paths, stop on errors |
| Merge readiness | `gh pr view <pr> --json mergeStateStatus` | Before merging; investigate `BLOCKED`, `BEHIND` or `DIRTY`, never bypass |
| Required checks | `gh pr checks <pr> --required --json name,workflow,bucket` | Read all expected buckets and verify the exact head; exit status alone is insufficient |
| Queue requirement and progress | `isMergeQueueEnabled`, `isInMergeQueue`, `mergeQueueEntry` via `gh api graphql` | Choose the applicable merge route and confirm queue state |

### Assemble and correct

| What | Command | When |
| --- | --- | --- |
| Start a candidate | `git switch -c <candidate> origin/main` | No open train accepts deliveries; stage locally while another is sealed |
| Add a delivery | `git merge --no-ff <delivery>` | Each approved head after ancestry verification, one merge commit each |
| Back out a conflicting delivery | `git merge --abort` | A delivery conflicts during assembly; return it to its owner |
| Refresh from main | `git merge origin/main` | Joining an open train; main overlaps before merge |
| Base dependent work | `git switch -c <work> <candidate-sha>` | Work needs an unmerged candidate; name that SHA when delivering |
| Evict an item | `git revert -m 1 <item-merge-sha>` | Train CI or glue review fails because of one item; then drop its release-note bullets |
| Re-land an evicted item | `git revert <revert-sha>`, then merge its fix | In a later train, with `cratis-engineering-consolidation-guard` |

### Publish and merge

| What | Command | When |
| --- | --- | --- |
| Shipping push | `git push -u origin <candidate>` | Gate green, review passed, ship bar met |
| Open the train pull request | `gh pr create --title … --body-file … --label <release-label> --assignee @me` | Once, after local verification |
| Record the cut or a split exception | `gh pr comment <pr> --body "<one line>"` | After opening; never in the release note |
| Swap a wrong label | `gh pr edit <pr> --remove-label <old> --add-label <new>` | Label decision changed; one command, never two intent labels |
| Bypass a batch window | Repository's hotfix label beside its intent label | Authorized urgent train; only when its merge triggers Publish, includes all pending changes and a pending `major` blocks it |
| Update the release note | `gh pr edit <pr> --body-file <pr-body>` | After joining, folding or evicting; recalculate intent, check the proposed body and label and verify the edit |
| Leave draft | `gh pr ready <pr>` | Existing draft ready to ship; does not stop version-branch prereleases |
| Request integration | The repository's requested-integration label, such as `run-integration` | Train pull request only, when repository policy requires it |
| Fold a superseded pull request | `gh pr close <n> --comment "Shipped in #<train>"` | Fold decided, closed before the train merges; `Will be folded into <candidate>` while assembly is pending |
| Cancel a superseded run | `gh run cancel <id>` per `cratis-engineering-ci-gates` | Only runs from this session's own superseded pushes |
| Merge directly | `mergePullRequest` with `expectedHeadOid` via `gh api graphql` | Final gate passed, no required queue, merge commit permitted |
| Enqueue | `enqueuePullRequest` with `expectedHeadOid` via `gh api graphql` | Final gate passed, required queue uses merge commits; never request auto-merge |
| Confirm merge | `gh pr view <pr> --json state,mergeCommit` | Do not report merged or advance the train on queue admission |
| Hand off | `cratis-session-handoff` | Checks or queue wait outlast the session |

### Never

- `gh pr merge --squash`, `--rebase`, `--auto` or `--admin`; `git rebase`,
  `git commit --amend`, `git push --force`. They rewrite shared history or bypass
  the gates the ship bar relies on.
- `--delete-branch` on `gh pr merge` or `gh pr close`: the worktree cleanup
  removes a branch only once its work has reached main, and a folded branch may
  not have.
- A pull request, CI run or requested-integration label for an item branch;
  a draft pull request opened to see what CI says.
- A lone merge of main pushed as a save point, or a push to discover whether
  untested code passes.
- A skip token in a pull request title, description or commit message. Remove it
  from the title or description before creating or editing the pull request; if
  the head commit carries one, a new commit with a clean message can restore
  PR checks; verify the new head before pushing. If a committed token cannot
  safely be corrected without rewriting history, stop and report it.
- Cancelling a release, publish or deploy run, or another session's watched
  merge.
- An agent merging or enqueueing a `major`.

## Done when

- The repository's exact assembled gate exited 0 for the tested SHA.
- Exact-head CI evidence and all expected required check buckets pass the
  final merge gate.
- The review log certifies every item, and the glue review passed.
- The conversation was reread immediately before merging, and the main-overlap
  check is empty or its merge was re-gated.
- The pull request checker and `policy / verify` pass for the final description
  and label.
- GitHub confirms the train merged with a merge commit, or a `major` is handed
  to a human. Any batch entry or publication status is reported separately.

No checklist replaces these behavioral and CI signals.

## What breaks

- **A pull request per item, or a delivery outside the train:** duplicate gates
  and fragmented releases replace one assembled check of the shipped change.
- **A growing frozen candidate:** late work invalidates the gate and the cut.
- **A delivery based on an unmerged train:** one item merge can smuggle in the
  entire prerequisite train, including excluded work.
- **A version-named or draft candidate:** eligible PR events can publish
  prereleases before anything was decided.
- **Re-merging an evicted branch:** after its revert, merging the same branch
  brings nothing back; the work silently never ships.
- **Green means permitted:** checks neither resolve objections nor approve a
  major release. The user's request and owning rules still govern effects.
