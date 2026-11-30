---
name: cratis-engineering-release-trains
description: Use when assembling finished branches into one release candidate. Not for waiting on its exact CI run (use cratis-engineering-ci-gates).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-engineering-release-trains/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# One assembled candidate, one release

A **candidate** is the branch assembling deliveries intended to ship together.
A repository includes its main checkout and all its worktrees. Consider their
concurrent work together, not as separate releases merely because it has
separate branches. One person or session assembles the candidate. Even a single
item ships as a train: the train is the PR, and item branches get no PR.

Read [candidate assembly](references/candidate-assembly.md) before selecting, folding, freezing, or evicting an item.

## Apply the ship bar

Check these six conditions. If one is missing, stop and report it instead of
making a speculative shipping push. Recheck the merge conditions after CI.

1. **Cause and design understood.** The change solves the named problem using
   established conventions. Product questions are resolved, not guessed.
2. **Behavior proved.** Changed behavior has specifications, or an explicit
   reason why they do not apply. The assembled local gate is green. Required
   integration coverage follows repository policy and must pass before merge;
   name anything that cannot run locally rather than calling it a local pass.
3. **Reviewed.** Each item head is certified in the review log and the
   train's glue review (merge resolutions, fix-ups, main-merge conflict
   resolutions) completed without Blockers or missing required evidence. A
   whole-change review is needed only for an item without a review-log entry.
4. **Release decision settled.** Confirm the candidate has the intended release label.
   For a major release, require explicit human confirmation and human merge.
   An agent never merges it; preparing the PR does not answer that checkpoint.
5. **Conversation reread.** Re-read the issues and PR, including comments and
   requested changes, before pushing and again immediately before merging.
   Resolve unanswered objections rather than treating green checks as consent.
6. **Main overlap checked.** Fetch main before merging. Compare it with the
   main base included in the tested head, on the candidate’s changed paths:
   `git log <candidate-base-sha>..origin/main -- <changed-paths>`. If main overlaps, merge it
   into the candidate and rerun the required gates and CI before merge.

## Push deliberately and finish

Batch local commits and review corrections into one meaningful shipping push.
After feedback, fix the full set, rerun the required gates, and push once.
Never push a lone merge of main as a save point or push just to discover whether
untested code passes.

Never put a CI skip token (`[skip ci]`, `[ci skip]`, `[no ci]`, `[skip actions]`, `[actions skip]`)
in a PR title or commit message. The merge commit inherits the PR title, so a
skip token can prevent every check from running on main. Remove such tokens
before creating or editing the PR; never rewrite an existing commit to do it.
If a committed token cannot be corrected without rewriting history, stop and
report the unsafe message rather than pushing it.

Create the PR and merge only within the authorized shipping scope. Non-major
releases use a merge commit; never squash or rebase. A human confirms and merges
every major release. Use `cratis-engineering-issue-hygiene`
for issue disposition and follow the repository's worktree cleanup procedure.

Do not enable auto-merge. Wait using `cratis-engineering-ci-gates`. If checks
outlast the session, leave a `cratis-session-handoff` with
valid preconditions, candidate and tested SHAs, PR, exact pending checks, and
the next steps. The next session must recheck the ship bar, not blindly merge
on green.

## What breaks

- **A PR per item or a delivery outside the train:** duplicate gates and fragmented releases replace an
  assembled check of the actual shipped change.
- **A growing frozen candidate:** late work invalidates the gate and cut.
- **Green means permitted:** checks neither resolve objections nor approve a
  major release. The user's request and owning rules still govern effects.

## How it is proven

Run the repository's exact assembled gate and inspect its successful exit.
Run `gh pr checks <pr>` before merge: required checks must pass for the tested
head. Confirm the review-log-certified items and glue review, fresh discussion, and main-overlap check.
If the repository supplies a PR policy check, run it for the final body and
label; a zero exit is the pass signal. No checklist replaces those behavioral
and CI signals.
