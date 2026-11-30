---
name: cratis-engineering-consolidation-guard
description: Use when folding branches, restoring commits or re-landing reverted work. Not for deciding whether to continue inherited work (use cratis-engineering-inherited-work).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-engineering-consolidation-guard/SKILL.md -->

# Consolidations and re-lands prove nothing was dropped

A **consolidation** is any branch whose job is to carry changes authored somewhere
else: several pull requests folded into one, reverted work brought back, commits
restored from an abandoned branch. Its **sources** are those original branches
and commits.

The combined tree is built and specified before it merges, and that is exactly
why loss goes unnoticed. A change deleted *by the merge itself* leaves nothing
behind to fail: a deleted specification cannot go red, and a file a conflict
resolution put back to its old content compiles fine. The guard compares the
result with every source, path by path, and turns each loss into a finding.

**A re-land is a consolidation.** Work that landed, was reverted and is landed
again has one source, the original change, and loses files the same way. Run
the same guard against that original change, not against the revert.

## When the guard applies

- Folding related work from two or more pull requests onto one branch.
- Re-landing reverted work, whether by reverting the revert, cherry-picking the
  original commits, or merging the original branch again.
- Restoring commits by cherry-pick: from a deleted branch, a closed pull
  request, or a backport.
- Reviewing any of the above before it merges.

It does not apply to merging the base branch into a feature branch (the base is
not a source), or to a fresh implementation that shares no history with the
work it replaces; there, specify the behavior instead.

## Consolidate without rewriting history

Preserve history: never rebase, squash or force-push.
Each permitted way to consolidate also records its source in history, which is
what lets CI find the sources without being told:

| Situation | Default | Recorded as |
| --- | --- | --- |
| Fold a pull request | `git merge --no-ff pr631` | a merge whose second parent is the folded tip |
| Restore commits | `git cherry-pick -x <sha>` | a `(cherry picked from commit <sha>)` line; verify it after resolving conflicts |
| Re-land reverted work | `git revert <revert-sha>` | `This reverts commit <revert-sha>.` |

Choose cherry-pick over reverting the revert when only some of the original
commits come back; every change left out is then a finding that needs a
disposition.

Use [source selection and the guard command](references/source-verification.md) for every consolidation. Read [verification details](references/verification-details.md) when interpreting findings or checking by hand.

## Disposition of every finding

Each finding gets exactly one disposition before the merge:

- **Restore it** in a new commit, for example
  `git restore --source=pr631 --worktree -- "$path"`, then review and commit.
  Restore a whole file only if it does not overwrite legitimate combined changes.
  Re-run the guard.
- **Accept it in history** when a rewritten commit differs only by conflict
  resolution (after reading its range-diff), or when two sources added the same
  specification path. Commit the disposition as a trailer, so CI honors it and
  the reviewer sees it; the guard prints each one as `disposition:`.

  ```bash
  git commit --allow-empty -m "Accept the conflict-resolved owner filter restoration" \
      -m "Consolidation-Allow-Rewritten: <sha>"
  ```

  `Consolidation-Allow-Spec-Delta: <n>` works the same way. The
  `--allow-rewritten` and `--allow-spec-delta` options are the local-only
  equivalents.
- **Remove it in its own pull request** when dropping part of a source is the
  point. A consolidation carries its sources whole; the removal, made after it
  merges, is then the reviewed change rather than a side effect of a merge.
- **Stop the consolidation** when the loss cannot be explained.

A merge resolution that reverts a file is a finding even when it was
intentional, because nothing else records the intent. Never clear a finding by
removing its source from the argument list. Explain each disposition in a pull
request comment; the description is the release note and carries no
verification notes.

## Make it a required check

Run a trusted copy of the guard on every pull request. Discover sources from
head history, fail on exit `1` and `2`, and require the protected workflow or
trusted check source with no bypass for merging identities. Follow the
[required check recipe](references/ci-required-check.md) to keep the PR from
changing the verifier that judges it.

## Pitfalls

- **Verifying against the revert.** A re-land's source is the original change;
  the revert's own diff only proves the revert was undone.
- **Passing the landed tip as a bare ref.** It is already in the base, so the
  script exits `2` with `already contained`; use `M^1..M^2` or `C^..C`.
- **Trusting a green build.** The specifications that would have failed are the
  ones the merge deleted.
- **Fixing a finding by force-pushing or squashing the branch.** That removes
  the evidence; restore the missing work in a new commit.
- **Folding from a branch name.** A deleted branch cannot be fetched again;
  `refs/pull/<n>/head` can.
