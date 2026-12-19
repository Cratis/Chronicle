---
name: cratis-engineering-inherited-work
description: Use when picking up a branch, pull request or agent session that someone else started, or when deciding whether stale work should still be continued, reworked or dropped. Not for resuming a session from the handoff note it wrote itself (use cratis-session-handoff).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-engineering-inherited-work/SKILL.md -->

# Inherited work is context, not proof

## Contents

- How inherited work behaves
- When to use this skill
- Guardrails
- Default path
- Capability catalog
- Report
- Pitfalls
- Verification

Work someone else started carries their assumptions, a base that has moved and claims nobody has re-checked. Two decisions come first: should this work still exist, and if so, what is actually in it. A merge that applies cleanly proves neither.

This Git and GitHub workflow does not depend on an application SDK. Commands use Git and `gh`; angle-bracket names are illustrative placeholders. `<target-repo>` is the pull request's `OWNER/REPO` and `<target-remote>` fetches that repository, not your fork. A branch-only source may live on a different `<source-remote>`.

## How inherited work behaves

- **A pull request is a moving pointer.** Its head can gain commits or be force-pushed while you read it. Pin the commit SHA, not the branch name; check it again before reporting. GitHub exposes the pull request head as `refs/pull/<n>/head` in the target repository, even if the contributor's branch was deleted. If unavailable, mark any recorded snapshot as historical.
- **The merge base splits two histories.** `<merge-base>..<head-sha>` is the inherited series; `<merge-base>..<base-sha>` is what the target gained since. Judge each separately.
- **Git compares text, not intent.** A clean merge means Git found no textual conflict. A replacement that solved the same problem in other files, a moved API or a changed invariant can still conflict in behavior.
- **Patch equivalence is a lead.** `git cherry` ignores whitespace and line numbers. A match is not proof of identical behavior; a squash, edit or reimplementation can evade a match.
- **Checks and approvals belong to what they ran against.** A green status or an approval from before the base moved, or before later commits, says nothing about the combined result.
- **Review threads are anchored to lines.** A later commit can make a thread outdated without addressing it, and a thread can be resolved without a fix.
- **A handoff note is its author's belief at one moment.** Its claimed head, its "done" list and its test results are claims to re-check.
- **Original commits preserve provenance.** A merge keeps their SHAs, authors and trailers intact. A rebase normally keeps author metadata but replaces commit IDs; amending or squashing also replaces original commits.

## When to use this skill

Use it when another person or another agent session started the work and you must decide whether it should still land, then verify and possibly finish it. Hand off to the neighbor that owns each adjacent task instead of repeating it:

- Resuming a session from its own handoff, or writing a handoff when the work continues elsewhere: `cratis-session-handoff`.
- Folding several branches or restoring commits and proving nothing was lost: `cratis-engineering-consolidation-guard`.
- Claiming the issue, posting issue events and closing as authorized: `cratis-engineering-issue-hygiene`.
- A repository whose own rules declare its workflow governed by Cratis Direct: [work in Direct](../cratis-engineering-work-in-direct/SKILL.md) replaces the GitHub and remote Git steps here (`gh`, `git fetch`, `git pull`, `git push`), including Fetch before you compare: judge from the checkout as it is and ask the person to fetch when it is stale.
- Scheduling the review of the delta after your changes: `cratis-engineering-review-rounds`.
- Commits, the pull request description and the release label: `cratis-commits-and-pull-requests`.
- Matching local checks to CI: `cratis-engineering-ci-gates`.

## Guardrails

- **History is append-only.** Never rebase, amend or force-push inherited work: preserve the original commits and provenance. Continue by merging; start Rework from the base and carry over only what belongs in the new design.
- **Someone else's worktree stays untouched.** Treat any uncommitted change, stash or unpushed commit you find as someone else's: read it, never stash, reset, check out or clean over it. Work in a separate worktree.
- **Picking up work authorizes reading, verifying and recommending.** It does not by itself authorize pushing to another person's branch, commenting on or closing their pull request, merging or changing the base (the `operational-safety` rule). When the request does not clearly cover an effect, recommend it and ask.
- **Closing someone else's pull request needs explicit authority.** Recommend closing with evidence; close only when the request or an applicable policy names that effect.
- **Fetch before you compare.** Fetch the head, the base and any related branch first, because a stale local ref gives a wrong verdict. If the branch is gone, resolve the pull request head ref or the recorded commit before judging what it contains.

## Default path

### 1. Record what was inherited

Resolve the source to facts you read yourself (see Resolve the source in the catalog):

- For a pull request: URL, state, draft flag, base, head repository and branch, **head SHA**, author, fork and maintainer-edit settings, checks and review decision. Read the [pull request evidence](references/pull-request-evidence.md) for complete review threads, conversation, and issue discovery; take the complete commits with authors and diff from pinned Git history.
- For a branch without a pull request: the remote branch tip, or the recorded commit when the branch is gone.
- For an agent session or handoff note: its claimed repository, branch, head and results, the user's later corrections, and any uncommitted, stashed or unpushed work in the worktree it names.

Compare the claimed head with the live source and report any mismatch. Pin the fetched head and base SHAs only when they match the independently read refs; if they moved, read both again before comparing. If a source is gone, distinguish assessment of a recorded commit from assessment of a live head. Then compute the merge base.

Done when the head SHA, base SHA, merge base and original commits with authors are recorded, or missing evidence is marked unknown.

### 2. Reconstruct the original goal

State the smallest coherent goal the work was trying to reach, from the issue, the pull request description and the commits together. Name the user-visible problem, not the diff. When those three disagree, report the disagreement; do not pick the most flattering reading.

Done when the goal is one sentence naming a user-visible problem, plus any disagreement between the sources.

### 3. Check what changed around it

Inspect the base's commits since the merge base, first on the paths the change touches, and search merged and open pull requests when titles, identifiers or behavior suggest a replacement or a competitor (see Compare with the base in the catalog). Look beyond overlapping lines:

- Is the same user-facing problem already solved on the base?
- Did APIs, types, schemas, dependencies or architectural boundaries move?
- Do both sides now own the same behavior or invariant?
- Was the code being changed deleted, moved or intentionally simplified?
- Would landing it restore an old behavior or create two ways to do one thing?
- Is the linked issue already closed, or closed by another pull request?
- Is the benefit still worth the maintenance cost?

Never call work current because Git reports no conflicts. Age alone is not evidence; neither is effort already spent.

Done when every question has an answer with evidence (a commit, a pull request, a file) or is marked unknown.

### 4. Decide a disposition, with evidence

| Disposition | When | Next step |
|---|---|---|
| **Continue** | The goal still stands and the implementation is still the right shape | Recommend keeping the series and finish it only if asked |
| **Rework** | The goal stands but the implementation would preserve the wrong design | Describe the smallest credible rewrite; build it only if asked |
| **Obsolete** | Superseded, already on the base, directionally wrong or no longer worth its cost | Cite concrete evidence and stop; ask before commenting on or closing anything |

Decide before changing anything. Recheck the source and base before reporting; if either moved, reassess or limit the recommendation to the pinned snapshot. If the request is for a disposition only, report it and stop even on Continue: no worktree, branch, implementation, or GitHub write. If a conflict later reveals a design disagreement, reconsider the disposition rather than guessing through it.

Done when one disposition is chosen with evidence and no implementation or publication change has been made.

### 5. Carry out the disposition

For requested **Continue** or authorized **Rework**, follow [continuing inherited work](references/continue-inherited-work.md) for the fresh worktree, reconciliation, final verification and credit. Otherwise go to the report.

If delivery is authorized, carry the verified change through `cratis-engineering-release-trains`, even for one item. Keep unverified work local; opening a draft to get CI evidence is not verification and can publish prereleases. Done when the reference's conditions hold, or no implementation or publication change was made.

## Capability catalog

Fetch and record each `FETCH_HEAD` immediately after a successful fetch, before the next fetch can replace it. Use the pinned SHAs in all comparisons, never infer them from a tracking ref. If `git rev-parse --is-shallow-repository` prints `true`, obtain complete history before calling the commit ranges complete.

### Resolve the source

| Operation | Command | Use when |
|---|---|---|
| Pull request facts | `gh pr view <n> -R <target-repo> --json url,state,isDraft,baseRefName,headRefName,headRefOid,headRepository,headRepositoryOwner,isCrossRepository,maintainerCanModify,author,title,body,reviewDecision,statusCheckRollup` | First read; `maintainerCanModify` is a setting, not proof that your credentials can write to the head repository |
| Check runs | `gh pr checks <n> -R <target-repo>`; `--required` for required checks only | Record the existing status, not proof for the combined result |
| Conversation and review threads | See Conversation and Review threads in the pull request evidence reference | Paginate the conversation, threads and each thread's replies; report every thread by ID |
| Linked issues | See Issue and release evidence in the pull request evidence reference | Follow GitHub links, PR prose and release evidence; open each issue by its full URL |
| Fetch the PR head | `git fetch --no-tags --refmap= <target-remote> refs/pull/<n>/head`, then `git rev-parse FETCH_HEAD` | Must equal `headRefOid`; if not, reread the PR and fetch again |
| Pin a remote branch | `git ls-remote --exit-code --refs <remote> refs/heads/<branch>`; `git fetch --no-tags --refmap= <remote> refs/heads/<branch>`, then `git rev-parse FETCH_HEAD` | Use both for the target base and for a branch-only source. Match the exact returned ref and SHA; no match means the branch is not advertised, while an access error leaves it unknown |
| Recorded commit | `git cat-file -t <sha>` prints `commit`; `git branch -a --contains <sha>` | A handoff names a commit and the branch is gone or renamed |
| Handoff preconditions | `git rev-parse HEAD`, `git branch --show-current`, `git worktree list` | Comparing a handoff note's claimed state with reality; a mismatch means the work moved, not that it is lost |
| Someone's local state | `git -C <path> status --porcelain`, `git -C <path> log @{upstream}..`, `git -C <path> stash list`, `git reflog` | An inherited worktree may hold uncommitted, unpushed or stashed work; read only |

### Compare with the base

| Operation | Command | Use when |
|---|---|---|
| Merge base | `git merge-base --all <base-sha> <head-sha>` | One result splits the histories; if missing, obtain complete history before judging; if multiple, inspect the divergence rather than treating an arbitrary base as definitive |
| Complete commit range | `git log --format='%H %an <%ae> %B' <merge-base>..<head-sha>` | Record commits, authors and trailers from the pinned history, not the bounded GitHub commit list |
| Complete change | `git diff <merge-base> <head-sha>`; `--name-only` for the touched paths | Read the inherited change without later base edits or a moving GitHub diff |
| Base changes since | `git log --oneline <merge-base>..<base-sha>`, adding `-- <paths>` for the touched paths | Start with affected paths, then widen |
| Patch-equivalence lead | `git cherry -v <base-sha> <head-sha>` | `-` is a patch-equivalence match and `+` is not; verify actual behavior either way |
| Moved or deleted code | `git log --oneline --diff-filter=DR <merge-base>..<base-sha> -- <path>`; `git log -S'<identifier>' --oneline <merge-base>..<base-sha>` | The change edits code the base removed, renamed or rewrote |
| Conflict preview | `git merge-tree --write-tree <base-sha> <head-sha>` | Exit 0 is textually clean, 1 has conflicts; updates neither worktree nor branch; does not test behavior |
| Competing or replacing work | `gh pr list -R <target-repo> --state all --search "<terms>"`; narrow with `--state merged --base <base>` or raise `--limit` | Titles, identifiers, errors or issue references suggest a replacement; bounded search is not evidence of absence |

### Continue and deliver

| Operation | Command | Use when |
|---|---|---|
| Separate worktree on a new branch | `git worktree add -b <work-branch> <new-path> <start-sha>`; `git -C <new-path> rev-parse HEAD` | Use an unused branch and path outside the repository per `local-work-artifacts`; HEAD must equal the pinned source SHA for Continue or the pinned base SHA for Rework |
| Bring history in | `git merge <base-sha>`; merge an advancing source by its pinned SHA after review | Continue only; Rework starts from base and selectively reconciles |
| Original commits kept | `git merge-base --is-ancestor <original-head-sha> HEAD` | Continue only; exit 0 proves original commits are ancestors unchanged |
| Co-author trailer | `git commit --trailer "Co-authored-by: <name> <email>"` | A commit you write carries their uncommitted, unpushed or reimplemented work |
| Verified identity | `git log --format='%an <%ae>'` on the contributor's commits | Verify author identity before adding a trailer; ask if you cannot verify it |
| Refresh source and base | Repeat the PR read or exact branch lookup and the pinned fetches | Compare the newly fetched SHAs against those reconciled before reporting and before publication |
| Source move or rewrite | `git merge-base --is-ancestor <previous-head-sha> <new-head-sha>`; `git log <previous-head-sha>..<new-head-sha>` for an advance; `git range-diff <old-base>..<previous-head-sha> <new-base>..<new-head-sha>` for a rewrite | Exit 1 on the ancestry check means non-ancestry, not an error-free merge plan; compare rewritten series and inspect their full diffs since range-diff normally omits merges |

### Effects that need authorization

| Operation | Command | Use when |
|---|---|---|
| Prepare and check publication | `node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --repo <target-repo> --base <base> --body-file <file> --label <release-label> --strict` | When authorized to deliver; exit 0 on the exact body and label, and review the title separately |
| Push the gated candidate | `git push <push-remote> <tested-sha>:refs/heads/<ship-branch>` | Only after the final inputs pass; use the remote you can write to, which can be your fork |
| Open the train's pull request | `gh pr create -R <target-repo> --base <base> --head <ship-head> --title "<title>" --body-file <file> --label <release-label>` | Only when authorized, all applicable checks pass, and the train needs a new PR; one release label at creation, never a draft. See Delivery in continuing inherited work for fork heads |
| Push in place | `git push <contributor-remote> <tested-sha>:refs/heads/<head-branch>` | Only when expressly requested, the final inputs pass and permission to the exact destination is verified |
| Credit note | `gh pr comment <new-pr-url> --body-file <file>` | When the release note cannot carry the original PR link and credit, and the comment is authorized |
| Comment on the original | `gh pr comment <original-pr-url> --body-file <file>` | When authorized to notify the original contributor |
| Close the original | `gh pr close <original-pr-url> --comment "<reason with a link to the evidence>"` | Only with explicit authority; do not delete the contributor's branch |

## Report

Lead with the disposition and reason. Then give, separating observed facts from judgment:

- what was inherited (source, head SHA, claimed versus real state);
- the reconstructed goal;
- meaningful changes on the base and any conceptual conflicts, or confirmation none were found;
- what you changed, what you verified and how, and what could not be verified;
- every review thread's status: fixed in the current head, still open, or no longer applicable;
- how credit was preserved;
- the remaining decision, including any closing of the original pull request left to the user.

## Pitfalls

- Trusting a green status from before the base moved.
- Treating the handoff's "done" list as the review of the code.
- Rebasing to "tidy" the history: it rewrites contributor commits and breaks the append-only rule.
- Merging the base and calling the work modernized without a disposition.
- Reading `git cherry` `+` lines as "not on the base" when the change landed squashed or edited.
- Closing or force-updating the original because the replacement is better.

## Verification

Before reporting, confirm the observed source and base SHAs, disposition evidence, the result of each re-run check or UNVERIFIED, and every review thread's status or a stated coverage gap. Verify no rebase, amend or force-push. On Continue check original head ancestry; on Rework check selective reuse and credit, not ancestry. Before publication require the final reconciled inputs and assembled candidate to pass.
