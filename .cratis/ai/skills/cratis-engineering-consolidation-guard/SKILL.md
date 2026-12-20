---
name: cratis-engineering-consolidation-guard
description: Use when a branch folds several pull requests, restores commits by cherry-pick or re-lands reverted work, or when reviewing such a branch before it merges. Not for deciding whether to continue someone else's unfinished work (use cratis-engineering-inherited-work).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-engineering-consolidation-guard/SKILL.md -->

# Verify a consolidation or re-land

## Contents

- What a consolidation is
- When the guard applies
- How the guard decides
- Default path
- Capability catalog
- Dispositions
- Required CI check
- Pitfalls

## What a consolidation is

A **consolidation** is any branch whose job is to carry changes authored
elsewhere: several pull requests folded into one, reverted work brought back,
commits restored from an abandoned branch. Its **sources** are those original
branches and commits.

The combined tree is built and specified before it merges, and that is exactly
why loss goes unnoticed. A change deleted *by the merge itself* leaves nothing
behind to fail: a deleted specification cannot go red, and a file a conflict
resolution put back to its old content compiles fine. The guard,
[scripts/verify-consolidation.sh](scripts/verify-consolidation.sh), compares the
result with every supplied source, path by path. It catches whole-file losses;
reviewers account for the sources and check partial differences.

**A re-land is a consolidation.** Work that landed, was reverted and lands again
has one source: the original change. Verify against that change, never against
the revert; the revert's own diff only proves the revert was undone.

## When the guard applies

- Folding related work from two or more pull requests onto one branch.
- Re-landing reverted work: revert the revert to restore it whole; cherry-pick
  only for a deliberate subset. Merging a tip already in the base does not
  restore its reverted changes.
- Restoring commits by cherry-pick from a deleted branch, a closed pull request
  or a backport.
- Reviewing any of the above before it merges.

It does not apply to merging the base branch into a feature branch (the base is
not a source), or to a fresh implementation that shares no history with the
work it replaces; there, specify the behavior instead. Deciding whether and how
to continue inherited work belongs to `cratis-engineering-inherited-work`, which
hands back here once the continuation folds or restores commits.

## How the guard decides

The guard uses Bash and Git, not an application SDK. Run it inside a clone with
full history and current refs; it fetches nothing. For Git prerequisites or a
manual fallback, read [verification details](references/verification-details.md).

For SDK-specific inspection of the folded code in its own skill:

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

1. **Resolve every source first.** A source's change is the diff from its fork
   point to its tip. If any source cannot be resolved, shares no history with
   its base, is already contained in its base or changes no files, the guard
   exits `2` before checking anything; a bad argument never yields a partial
   verdict.
2. **Commits.** When a source tip is an ancestor of the consolidation (a true
   merge, or a re-land whose commits are already in history), every commit pairs
   with itself however much the resolution threw away, so this check only
   prints a note and the content check decides. Otherwise each source commit
   needs a patch-identical commit among the consolidation's own commits; an
   unmatched one is classified with `git range-diff` as dropped or rewritten.
   Merge commits and empty commits are not paired; the content check covers
   what they carried.
3. **Content.** For every path the source touched: an added, renamed or copied
   file must exist; a modified file must exist and must not still hold its
   pre-change content; a deleted file must not hold its pre-change content
   again. This is the check that sees a merge resolution reverting a file.
4. **Specification ratchet.** The consolidation must carry at least as many
   specification files as the base had where the consolidation left it, plus
   every source's net addition. The guard sums source counts, so overlapping
   sources can count the same path twice; the content findings name paths.
5. **Dispositions.** `Consolidation-Allow-…` commit trailers in the
   consolidation's history are applied like the matching options and printed as
   `disposition:` lines.

`review:` and `unclassified change` notes do not raise the finding count. Audit
both: byte comparison cannot judge partial loss or unclassified changes.

## Default path

Names such as `pr631` and `consolidate/backlog-filters` are illustrative.

1. **Fetch the base and every source by its pull-request ref.**
   `refs/pull/<n>/head` survives the branch being deleted; a branch name does not.

   ```bash
   git fetch origin
   for n in 631 640 652; do git fetch origin "+refs/pull/$n/head:pr$n"; done
   ```

   Done when `git rev-parse pr631` equals
   `gh pr view 631 --json headRefOid --jq .headRefOid` for each pull request.
   When they differ the pull request moved: fetch again (the `+` lets a
   force-pushed head replace the old one) and fold the new commits.
2. **Consolidate without rewriting history.** Start a new branch from the
   fetched target, for example `git switch -c consolidate/backlog-filters origin/main`.
   Run `git merge --no-ff pr631`, once per pull request with its corresponding
   ref. Use the alternatives under Consolidation methods only when their
   conditions apply. Do not rebase, squash or force-push: they can erase the
   provenance the guard and CI need.
3. **List the sources history records** and compare them with the ones you
   intended:

   ```bash
   guard='/path/to/installed/skill/scripts/verify-consolidation.sh'
   bash "$guard" --discover consolidate/backlog-filters
   ```

   Compare the output with an independent inventory of intended originals
   and every fold, using `git rev-parse pr631 pr640 pr652` for tip identities.
   Keep both tips of a repeated fold as provenance; audit shared specification
   paths once. Block an empty or mismatched list for a known consolidation.
   For a re-land, see Source arguments and the worked example in
   [verification details](references/verification-details.md).
4. **Run the guard** with the consolidation first and every source after it.
   Check that the spec selector is valid and matches the repository's actual
   spec paths before trusting the count (see Specification path audit in
   [verification details](references/verification-details.md)):

   ```bash
   bash "$guard" consolidate/backlog-filters pr631 pr640 pr652
   ```

   A clean automated run exits `0`, reports a nonzero path count and ends with
   `0 finding(s)` without errors. This is not proof that every change survived.
5. **Inspect every `review:` and `unclassified change` note.** Compare the
   named path in the fork, source and candidate. When a note prints a diff,
   use its refs but pass the path as a quoted argument, not executable text.
   Treat an unexplained difference as a finding.
6. **Give every finding a disposition** (see Dispositions), then rerun and
   review the exact new head. If the spec count is inflated by overlapping
   sources, audit paths before recording a delta; do not omit a recorded tip.
7. **Post the source reconciliation, exact command, result and dispositions
   as a pull-request comment**, so a reviewer can repeat the check. The
   description is the release note and carries no verification notes.

## Capability catalog

### Consolidation methods

| Method | Use when | Recorded in history as |
| --- | --- | --- |
| `git merge --no-ff <source>` | Default: folding a pull request or branch whole | a merge whose non-first parent is the folded tip |
| `git cherry-pick -x <sha>` | Restoring chosen commits, or only part of reverted work | `(cherry picked from commit <sha>)`; confirm the line is still in the message after resolving a conflict |
| `git revert <revert-sha>` | Re-landing everything a revert removed | `This reverts commit <revert-sha>.`; discovery follows it to the original change |
| Squash, rebase, copied files, re-implementation | Do not use for a consolidation; if encountered, audit with explicit sources for diagnosis and repair the provenance before merging | no reliable record for discovery |

For a deliberate partial restoration, record the intended commit subset up
front and audit the excluded changes, including any merge resolution. Do not
remove a source from verification just to clear a finding.

### Source arguments

| Argument | Compares | Use for |
| --- | --- | --- |
| `<ref>` | the change since `merge-base(<base>, <ref>)` | a folded branch or pull-request head that has not landed |
| `<from>..<ref>` | the change since `merge-base(<from>, <ref>)` | any work that already landed; required there |
| `M^1..M` | the tree shipped by merge `M` relative to its first parent, including resolution changes | re-landing a merge reverted against its first parent |
| `C^..C` | one commit | a single restored commit, or a pull request that landed as one commit |

A landed tip is already in the base, so as a bare ref it compares nothing and
the guard exits `2` with `already contained`. Use two dots, not three. If
re-land discovery reports `M^1..M^2`, confirm the original revert used the
first parent and verify `M^1..M` instead; the second parent is not the shipped
tree. For a different mainline parent, specify that parent's range to `M` and
require CI to verify the same range.

### Modes

| Invocation | Does |
| --- | --- |
| `verify-consolidation.sh [options] <consolidation> <source>...` | Verifies the consolidation against every source; needs at least one source. |
| `verify-consolidation.sh --discover [--base <ref>] <consolidation>` | Prints one recorded source per line: non-first merge parents not in the base, `<sha>^..<sha>` from cherry-pick messages, and ranges from standard revert-of-revert messages. Correct merge re-land ranges as above. Empty output is possible. Exits `2` for an unresolved commit named by a revert or an incorrect argument count. |
| `verify-consolidation.sh --self-test` | Exercises known losses, dispositions and bad arguments in a scratch repository; exits `0` when the cases behave as expected, `1` for failed assertions. Run it after script changes and before relying on a copy in CI. |
| `verify-consolidation.sh --help` (or `-h`) | Prints usage and exits `0`. |

Options come before the consolidation: the first argument that is not an
option starts the consolidation and source list, so an option written after it
is read as a source and the run exits `2`. `--` ends the options explicitly.

### Options

| Option | Default | Use when |
| --- | --- | --- |
| `--base <ref>` | `origin/main` | The consolidation targets another branch; in CI, pass the pull request's base SHA. |
| `--spec-pattern <regex>` | `.cs`, `.ts` and `.tsx` files under `for_*`/`when_*` folders | Select specs elsewhere, for example `'_test\.go$'`. An extended regex over tracked paths; validate both syntax and selection independently. The guard can count zero even on a regex error. |
| `--allow-rewritten <sha>` | none | Accepting one rewritten commit locally after reading its range-diff. A prefix of at least 7 characters of the commit SHA; a shorter value is silently ignored. Repeatable. |
| `--allow-spec-delta <n>` | `0` | Allows up to `n` fewer spec files locally; set `n` to the overcount proven by the path audit. A decimal whole number; given twice, the last wins. |
| `--creation-factor <n>` | `90` | Tune `git range-diff` pairing: raise it for heavily rewritten commits misclassified as dropped, lower it for unrelated pairings. Stay within 0–100 for ordinary tuning; the guard checks whole-number syntax, not a 100 cap. |

The options accept locally; CI honors only what history records, so commit the
disposition as a trailer when CI must see it.

### Commit trailers

| Trailer | Effect |
| --- | --- |
| `Consolidation-Allow-Rewritten: <sha>` | Same as `--allow-rewritten <sha>`. |
| `Consolidation-Allow-Spec-Delta: <n>` | Added to `--allow-spec-delta`; several add up. A value that is not a whole number exits `2`. |

Trailers count from every commit between where the consolidation left the base
and its tip, including commits inside folded sources, so a reviewer approves
each printed `disposition:` line, not just the green result. They must sit in
the message's last paragraph to be read as trailers.

### Output

| Line | Meaning | Usual disposition |
| --- | --- | --- |
| `FAIL … has no counterpart in the consolidation; it was dropped` | A source commit is missing. | Restore with `git cherry-pick -x`. |
| `FAIL … survives with a different patch` | The commit was rewritten; the line prints the `git range-diff` command to read. | Accept when the difference is only conflict resolution; otherwise restore. |
| `FAIL … has no patch-identical counterpart, but range-diff pairs it` | `range-diff` pairs it, but no commit has an identical patch; the pairing status is printed. | Read the range-diff and decide. |
| `FAIL … added '<path>', which does not exist in the consolidation` | An added file was lost. | Restore. |
| `FAIL … modified '<path>', which does not exist in the consolidation` | A modified file was deleted. | Restore. |
| `FAIL … modified '<path>', but the consolidation still holds the pre-change version` | The resolution reverted the file. | Reapply the source's change. |
| `FAIL … deleted '<path>', but the consolidation still holds the pre-change version` | The deletion was undone. | Delete it again. |
| `FAIL specification ratchet: …` | Fewer specification files than accounted for. | Audit the paths; accept only the proven overcount, never the raw shortfall. |
| `review: '<path>' differs from the source tip` | Partial difference; command to read it is printed. | Read; a loss becomes a finding. |
| `review: '<path>' was renamed to '<new>' but still exists` | A rename left the old path behind. | Read. |
| `review: '<path>' was deleted by the source but exists, changed` | Another change rewrote a deleted file. | Read. |
| `unclassified change` | A change kind the guard does not judge, such as a type change. | Inspect by hand. |
| `commits: tip is an ancestor of the consolidation …` | The commit check is skipped by design. | None. |
| `allowed rewrite:`, `disposition:` | An accepted rewrite or recorded trailer. | Reviewer approves it. |

Each source prints a `== <source> (change since <fork>, tip <tip>)` header. After
the sources, `== specification files: consolidation has <n>, base plus sources
account for <n>` shows the ratchet, and the run ends
`Checked <n> source(s), <n> path(s), <n> commit(s) compared; <n> finding(s).`

### Exit codes

| Code | Meaning |
| --- | --- |
| `0` | No automated findings in verification mode. Not proof of source completeness, specification coverage or survival. |
| `1` | Findings; every one needs a disposition before the merge. |
| `2` | Could not run, with an `ERROR` line or the usage on standard error: an unknown option, a missing or non-numeric value or spec-delta trailer, no source given, an unresolvable ref, a source that shares no history with its base, is already contained in it or changes no files, or a discovery failure. Never a pass, and no trailer clears it. |

## Dispositions

Each finding gets exactly one disposition before the merge:

- **Restore it** in a new commit, then re-run the guard. Take the fork and tip
  SHAs from the source's `==` header line.
  - A lost or reverted file that nothing else changed:
    `git restore --source="$tip" --staged --worktree -- "$path"`.
  - A file other sources or the base also changed: reapply only this source's
    change, `git diff "$fork" "$tip" -- "$path" | git apply --3way`, so a
    whole-file restore does not overwrite legitimate combined work.
  - An undone deletion: `git rm -- "$path"`.
  - A dropped commit: `git cherry-pick -x "$sha"`.
- **Accept it in history** when a rewritten commit differs only by conflict
  resolution (after reading its range-diff), or for an audited specification
  overcount. In the latter case, record the duplicate paths and accept only the
  excess from counting them more than once. Commit the disposition as a trailer
  so CI honors it and the reviewer sees it:

  ```bash
  git commit --allow-empty -m "Accept the conflict-resolved owner filter restoration" \
      -m "Consolidation-Allow-Rewritten: <sha>"
  ```

- **Remove it in its own pull request** when dropping part of a source is the
  point. A consolidation carries its sources whole; the removal, made after it
  merges, is then the reviewed change rather than a side effect of a merge.
- **Stop the consolidation** when the loss cannot be explained.

A merge resolution that reverts a file is a finding even when it was
intentional, because nothing else records the intent. Never clear a finding by
removing its source from the argument list. Explain each disposition in a
pull-request comment.

## Required CI check

A guard an agent can skip is a suggestion. Run a trusted copy on every pull
request: discover sources from head history, fail on nonzero exit, and require
independent reviewer reconciliation of intended and discovered sources even
when CI is green. Require the protected workflow or a trusted check source
with no bypass for merging identities. Read the
[required check recipe](references/ci-required-check.md) when adding or
reviewing that workflow; it keeps the pull request from changing the verifier
that judges it.

## Pitfalls

- **Verifying against the revert.** A re-land's source is the original change.
- **Passing a landed tip as a bare ref.** The guard exits `2` with
  `already contained`; use `M^1..M` or `C^..C`.
- **Trusting a green build.** The specifications that would have failed are the
  ones the merge deleted.
- **Trusting an unchecked spec selector.** An invalid or mismatched pattern
  can leave a silent zero count; verify expected matches independently.
- **Fixing a finding by force-pushing or squashing.** That removes the evidence;
  restore the missing work in a new commit.
- **Folding from a branch name.** A deleted branch cannot be fetched again;
  `refs/pull/<n>/head` can.
- **Verifying stale refs.** The guard never fetches; fetch the base and every
  source first.
