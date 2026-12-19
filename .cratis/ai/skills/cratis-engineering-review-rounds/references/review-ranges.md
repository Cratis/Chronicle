<!-- cratis-ai-managed: skills/cratis-engineering-review-rounds/references/review-ranges.md -->
# Pin and verify review ranges

## Contents

- Pin the target
- Build each delta
- Review release-train glue
- Share only when authorized

## Pin the target

For a pull request, resolve its hosting repository (`host/owner/repo`) and numeric PR from the request. Do not infer either from the current branch, an unqualified remote, or the fork that owns the head. Read the target explicitly:

```text
gh pr view <number> --repo <host/owner/repo> --json url,number,baseRefName,baseRefOid,headRefOid
```

Verify the returned URL and number belong to the intended repository and PR. Pin `baseRefOid` as the base tip and `headRefOid` as the review head. Both must resolve locally as commits (`git rev-parse --verify <oid>^{commit}`). If objects are missing, fetch only from the verified target repository when authorized; `git fetch <verified-remote> refs/heads/<base-ref> refs/pull/<number>/head` can retrieve the base and a head from a fork. Confirm the pinned objects now exist; fetched refs are not replacements for the pinned OIDs.

Use `git rev-parse HEAD` to match the pinned head and `git status --porcelain` to confirm a clean checkout before briefing reviewers. If the checkout is stale, dirty, or in a different repository, stop or arrange an authorized clean checkout of the pinned head without disturbing concurrent work. Run `git merge-base --all <base-tip-oid> <head-oid>`; require one verified fork point. A missing or ambiguous fork point means **Incomplete**, not an arbitrary comparison.

For a local branch, resolve its intended integration ref and committed `HEAD` to full OIDs; compute the fork point from those OIDs. For a whole-change review, use `git diff <base>..<head>`. For preliminary feedback only, use `git diff HEAD` plus relevant files from `git ls-files --others --exclude-standard`.

Re-read the same PR identity and both OIDs before certifying a current PR or posting about it. If any changed, keep the completed work as historical coverage only; verify the new snapshot and identify its uncovered range. Never treat results for the old head as approval of the new one.

## Build each delta

Use each slot and partition's last actually examined SHA as `since` and keep
its logged comparison base. Keep earlier starts for portions the prior report
left unexamined. If no prior examination exists, review that partition's
original base-to-current-head scope rather than starting from another slot's
head. If the comparison base moved or history was rewritten, reconcile the
current whole-change diff with the earlier scope so any newly exposed change
gets reviewed. Check `git merge-base --is-ancestor <since> <head>`: exit 0
means ancestry, exit 1 means no ancestry, and any other failure is an evidence
gap. Do not infer a rewrite from a missing object.

- **Linear additions:** Inventory the commits with
  `git rev-list --parents <since>..<head>`. If ancestry holds and the range is
  linear, `git diff <since>..<head>` shows the net corrections. Check them and
  the prior findings; inspect individual patches when history itself matters,
  such as for checked-in secrets or migration ordering.
- **Merges:** Use that same full graph inventory, not first-parent history
  alone. Treat a merge as base-only only if it has exactly two parents, the
  first is on the item line, the second is in the pinned target base's history,
  and commits brought in only through that parent are independently accounted
  for as upstream rather than unreviewed item work. Use
  `git merge-base --is-ancestor <second-parent> <pinned-base-tip>` to check
  ancestry, not as sole proof. Only then use `git show --remerge-diff <merge>`
  to help separate changes from Git's reconstructed merge. An empty remerge
  diff is not proof that the merge was clean or that no review is needed.
- **Rebase or amend:** Compare the old slot/partition range and the new one
  with `git range-diff <logged-base>..<since> <current-base>..<head>`. Check
  added, dropped, reordered and changed patches; default range-diff ignores
  merges and its pairings are heuristic. Inventory both ranges with
  `git rev-list --parents`, and reconcile the old and new whole-change diffs
  so changes hidden by the pairing or by the new base are accounted for.

Explicitly cover side-branch commits and skipped merges, including octopus
merges. Compare recorded merge results against each parent
(`git diff <parent> <merge>`), including conflict paths where Git may have kept
one side. Reconcile the inventory and review evidence with
`git diff <since>..<head>` for an ancestor delta and the current
`git diff <current-base>..<head>`. Explain upstream differences rather than
skipping them by path or assuming a command emitted all changes. For rewrites,
account for changed or removed merges in the old inventory too. Mark the scope
**Incomplete** if prior coverage, verified upstream changes and new evidence
do not account for every commit, merge and net tree difference.

## Review release-train glue

Pin the train base, recorded train head, and each certified item SHA in train order. Inventory the actual train history (`git rev-list --parents <train-base>..<train-head>`); retain the actual merges, their parents and fix-up commits as review inputs. A replay is a baseline, not a substitute for the actual history.

When authorized, use a fresh, detached scratch worktree outside the repository tree, not a directory nested in `.ai-work`. Keep notes and diffs under the repository's ignored `.ai-work`. Start from the pinned train base and replay each certified item head in train order:

```text
git worktree add --detach <external-scratch-path> <train-base>
git -C <external-scratch-path> merge --no-ff --no-edit <item-head>
```

Replay only clean merges. After each successful step, verify that the expected item is integrated and the scratch tree is clean before continuing. If all steps are clean, compare the resulting tree with the recorded train head (`git -C <external-scratch-path> diff HEAD <train-head>`). Review that difference and the actual merges and fix-ups not explained by the clean replay and certified item coverage; do not miss a resolution just because a later fix-up canceled its net effect.

On a conflict, stop replay; never stage or commit the scratch contents to simulate a resolution. Keep the merge diagnostics and enumerate unmerged paths with `git -C <external-scratch-path> ls-files --unmerged`. Identify the corresponding recorded merge and compare its result against **both** actual parents on **every** conflicted path (`git diff <parent> <recorded-merge> -- <path>`), including paths involved in renames or deletions. Use `git diff --raw --no-abbrev <parent> <recorded-merge> -- <path>` to see full object IDs and modes for binary or structural changes. An unchanged result relative to one parent is not proof of no resolution: Git can leave one side in the worktree without markers, and the train may have chosen that side. Inspect the remaining actual merges against each parent and the fix-ups against their parent; reconcile with the net train diff and certified item coverage. If the recorded merge cannot be matched, a conflict cannot be independently assessed, or the remaining glue cannot be accounted for, mark glue coverage **Incomplete**. Other replay failures are not evidence of a clean merge either.

Clean up only the scratch worktree created for review, following `local-work-artifacts` and local guards. Abort an in-progress replay merge only in that scratch checkout; remove it without force only once clean and permitted. Do not remove a delivery worktree as scratch. Run the required gates separately on the actual train head, not the replay.

## Share only when authorized

Keep reports local by default. A request to review does not authorize a
comment. A direct request or accepted policy must authorize posting to the
verified PR; otherwise return the local verdict without publishing. Prepare
only a summary. Scan material to be shared with `gitleaks dir <dir>` or the
repository's equivalent and redact findings and other sensitive content. Do
not attach scratch material. Include only examined ranges, the pinned head
and any limits; do not present provisional evidence as approval. Recheck the
PR identity and pinned OIDs immediately before posting. If they still match
and posting is authorized, use
`gh pr comment <number> --repo <host/owner/repo> --body-file <redacted-summary>`.
Do not publish the review in release notes.
