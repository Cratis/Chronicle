<!-- cratis-ai-managed: skills/cratis-engineering-consolidation-guard/references/verification-details.md -->
# Consolidation verification details

## Why commit pairing is not enough

`git range-diff` compares commits, not the resulting tree.

- **After a true merge, every folded commit is an ancestor of the
  consolidation** and pairs with itself, however much the merge resolution
  threw away. A re-land is the same: the original commits are already in the
  base's history.
- **What matters is per path.** A file the source added must exist; a file it
  modified must not still hold its pre-change content; a file it deleted must
  not hold its pre-change content again. That content check is the one that sees
  a resolution reverting a file.
- **Pairing still matters when commits are copied.** After cherry-picks, a
  source commit with no identical patch in the consolidation was dropped or
  rewritten. The script matches by `git patch-id` first, because the `-x` line
  alone makes `range-diff` report every cherry-pick as changed.
- **Byte equality catches whole-file loss, not partial loss.** The script lists
  every path that differs from the source tip as `review:`; read
  `git diff <source-tip> <consolidation> -- <path>` for each one another source
  or the base does not explain.

The specification ratchet covers what the other checks share a blind spot for:
the consolidation must carry at least as many specification files as the base
plus each source's net addition. It is a count, so read the content findings
first; they name the paths.

## Check by hand

For each source, resolve the source tip and its fork with the source rules in
the entry point. Compare the fork with the source tip using `git diff --name-status`
and then compare the source tip with the candidate on every changed path.
Use `git range-diff` for rewritten commits when available; otherwise compare
the source patches with the candidate commits. Count specification files at the
candidate and base, and compare the net change with the sum of source deltas.
Inspect partial differences and document each disposition; an empty comparison
does not prove that a source survived.
