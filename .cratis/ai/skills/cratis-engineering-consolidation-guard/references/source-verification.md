<!-- cratis-ai-managed: skills/cratis-engineering-consolidation-guard/references/source-verification.md -->
# Selecting sources and running the guard

## Name the sources

A source is either a ref or a range `<from>..<ref>`. A bare ref means the change
since `merge-base(<base>, <ref>)`; the range means the change since
`merge-base(<from>, <ref>)`.

| Source | Argument |
| --- | --- |
| A folded pull request | `git fetch origin "refs/pull/631/head:pr631"`, then `pr631` |
| A merged pull request being re-landed, merge commit `M` | `M^1..M^2` |
| A single commit `C`, or a pull request that landed as one commit | `C^..C` |
| A branch commits were cherry-picked from | its head ref, or `C^..C` per commit |

Fetch the pull request's own head ref rather than its branch: `refs/pull/<n>/head`
survives the branch being deleted.

Work that already landed needs the range form. Its commits are ancestors of the
base, so `merge-base(<base>, <ref>)` is the tip itself and the comparison would
be empty; the script refuses that with exit `2` rather than reporting a pass.

Confirm a folded branch has not moved since it was fetched. When
`gh pr view 631 --json headRefOid --jq .headRefOid` differs from
`git rev-parse pr631`, fetch again and fold the new commits before verifying.

## Run the guard

Execute [scripts/verify-consolidation.sh](../scripts/verify-consolidation.sh) inside
the repository, with the consolidation ref first and every source after it.

The guard needs Git with `range-diff` and `init -b` support (also used by the
self-test). If unavailable, use the [manual checks](verification-details.md).

```bash
guard=<skill-directory>/scripts/verify-consolidation.sh
git fetch origin
for n in 631 640 652; do git fetch origin "refs/pull/$n/head:pr$n"; done
"$guard" consolidate/backlog-filters pr631 pr640 pr652
```

A re-land of a merged pull request, given the original merge commit:

```bash
landed=<original-merge-sha>
"$guard" reland/dashboard-counters "$landed^1..$landed^2"
```

Options: `--base <ref>` (default `origin/main`), `--spec-pattern <regex>` for a
repository whose specifications are not `for_*`/`when_*` folders,
`--allow-rewritten <sha>` and `--allow-spec-delta <n>` for dispositions, and
`--creation-factor <n>` for `git range-diff` pairing.

Before choosing sources by hand, list the ones history records and compare:

```bash
"$guard" --discover consolidate/backlog-filters
```

A source on one list and not the other is a finding of its own: either a fold
that was not intended, or an intended one that never happened.

**Pass:** exit `0` with `0 finding(s)` and a nonzero path count. Exit `1` lists
findings. Exit `2` means it could not run (an unresolvable ref, or a source
with nothing to compare); that is never a pass.
After changing the script, run `"$guard" --self-test`;
it plants each kind of loss in a scratch repository and passes only when every
one is reported.
