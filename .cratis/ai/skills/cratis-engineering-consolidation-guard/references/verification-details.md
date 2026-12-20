<!-- cratis-ai-managed: skills/cratis-engineering-consolidation-guard/references/verification-details.md -->
# Consolidation verification details

## Contents

- Prerequisites
- Why commit pairing is not enough
- Re-land a first-parent merge
- Specification path audit
- Check by hand

## Prerequisites

Use Bash, Git, `grep` with extended regex support, and a full clone containing
both the source and candidate history. A repository-local verifier that only
accepts bare folded refs needs `git range-diff` for each fold; it cannot run
this workflow's discovery or re-land checks. Use the installed guard for those
cases. It uses `git patch-id --stable` for copied commits and `git range-diff`
for unmatched patches. Its disposition handling needs Git's `%(trailers:…)`
pretty format, and `--self-test` needs `git init -b` and writable temporary
storage. Check the Git available to both the local shell and CI; if it lacks
`range-diff`, use the manual check below, not an unchecked script result.

## Why commit pairing is not enough

`git range-diff` compares commits, not the resulting tree.

- **After a true merge, every folded commit is an ancestor of the
  consolidation.** Ancestry proves nothing about what the merge resolution
  kept. For a re-land on the same history, the original commits are already
  ancestors too.
- **What matters is per path.** A file the source added must exist; a file it
  modified must not still hold its pre-change content; a file it deleted must
  not hold its pre-change content again. That content check is the one that sees
  a resolution reverting a file.
- **Pairing still matters when commits are copied.** The script starts with
  `git patch-id --stable`, so a cherry-pick's provenance line does not count as
  a patch rewrite. For an unmatched source patch, inspect the paired candidate
  or locate the equivalent change before deciding that it was dropped.
- **Inspect both kinds of notes.** For a `review:` note, read
  `git diff "$tip" "$candidate" -- "$path"`. For a surviving rename origin,
  inspect both paths. For `unclassified change`, inspect the fork-to-tip and
  tip-to-candidate diffs, including mode and object type. Neither kind of note
  is an automated finding, and not all notes print a command.

## Re-land a first-parent merge

On a branch cut from the current target, identify the original landed merge
and the commit that reverted it. Here `owner-filter-merge` and
`owner-filter-revert` stand for those two refs. Confirm the revert reversed
`git diff "$landed^1" "$landed"`. Then reverse the revert, keeping the
`This reverts commit …` line, and verify the shipped delta:

```bash
landed=owner-filter-merge
revert=owner-filter-revert
git diff --name-status "$landed^1" "$landed"
git revert --no-edit "$revert"
bash "$guard" --discover HEAD
bash "$guard" HEAD "$landed^1..$landed"
```

Resolve any conflicts against the shipped tree, not just the old topic tip.
Discovery may print the merge's first-parent-to-second-parent range; reconcile
it to the original merge and pass first-parent-to-merge instead. Check for
nonzero compared paths, no errors and zero findings, then audit the notes. In
particular, look for paths or hunks written by the original merge resolution:
those are not included as shipped by checking only its second parent. Re-merging
that parent cannot restore the change when it is already an ancestor. If the
original landing was a single commit, verify `C^..C` instead.

## Specification path audit

1. Check the selector on tracked paths at the base and source tips. For a
   custom pattern, for example `spec_pattern='_test\.go$'`, run
   `git ls-tree -r --name-only "$tip" | grep -E -- "$spec_pattern"` with
   Bash's `pipefail` enabled. Inspect the matches against known spec and
   non-spec paths. Grep status `1` means no matches; errors fail validation.
   Do not trust a zero count where specs exist. Quote the pattern and avoid a
   leading `-`, which the guard's grep can interpret as an option. Pass the
   validated custom selector with `--spec-pattern`; otherwise check that the
   default convention covers the specs you intend to protect.
2. List spec additions and deletions using
   `git diff --name-status --no-renames "$fork" "$tip"` for **every** source
   and the same selector (treat a rename as a removal and an addition).
   Reconcile those lists with the tracked spec paths at the candidate's fork
   and candidate. Count each shared addition or deletion once; resolve
   add/remove conflicts against the intended tree. Also inspect content for
   shared paths: a different spec with the same name does not prove survival.
3. Keep both tips of a repeated fold in the guard invocation. If one added
   `for_owner_filter/when_enabled/spec.cs` and a later tip includes that same
   addition, the guard expects two files but the audit expects one. After
   confirming all expected spec paths and content survive, allow exactly one
   overcounted addition, not the whole observed count shortfall. Record the
   audited paths and the `Consolidation-Allow-Spec-Delta: 1` trailer so the
   required check sees the correction. Never infer a delta from ancestry or
   from the count alone; extras elsewhere can also hide a missing spec.

## Check by hand

1. Reconcile intended originals against the candidate's recorded history.
   Resolve each fork and tip as in Source arguments, then enumerate paths with
   `git diff --name-status --find-renames "$fork" "$tip"`. A known source
   without compared paths is not verified.
2. Compare each path in the fork, source and candidate. Check existence for
   adds and rename destinations, compare with the fork for modifications and
   deletions, and inspect partial changes, rename origins and type changes.
   Use tree and path diffs to verify modes and contents, not just blob IDs.
3. For copied commits, match stable patch IDs on both sides. Without
   `range-diff`, inspect unmatched patches individually with `git show` and
   compare their affected hunks with the candidate diff. Identify the exact
   counterpart or how the tree carries each intended hunk; unexplained loss
   blocks the merge. Compare merge-resolution changes in the tree even if the
   commits are ancestors.
4. Audit specification paths as above. Record the compared refs, path count,
   differences and dispositions; a manual audit does not replace a required
   check.
