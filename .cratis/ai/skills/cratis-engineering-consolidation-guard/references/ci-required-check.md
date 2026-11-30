<!-- cratis-ai-managed: skills/cratis-engineering-consolidation-guard/references/ci-required-check.md -->
# Consolidation guard as a required CI check

## Contents

- What makes it unskippable
- Workflow
- Make the check required
- What discovery cannot see

## What makes it unskippable

An agent asked to "run the guard before merging" can forget, run it against the
wrong sources, or read exit `2` as a pass. A required check removes all three:

- **It runs on every pull request.** The job decides whether the branch is a
  consolidation, so no one has to label it. A workflow-level `paths` filter
  would leave the required check pending on unrelated pull requests; decide
  inside the job instead.
- **It discovers the sources from history.** `--discover` reads merge parents
  the base does not contain, `cherry-pick -x` lines and reverts of reverts. The
  author does not have to supply a list, but discovery cannot recover history
  the consolidation did not record.
- **It fails on `1` and on `2`.** A source that cannot be resolved or compared
  fails the check; unknown is not pass. A `cherry-pick -x` of a commit that was
  never pushed or whose ref the checkout cannot fetch stays at `2`. Make the
  source available under an authorized fetchable ref. No trailer clears it.
- **Dispositions live in history.** An accepted rewrite or specification delta
  is a `Consolidation-Allow-Rewritten:` or `Consolidation-Allow-Spec-Delta:`
  commit trailer, which the job honors and prints as `disposition:`. A green
  run does not approve those exceptions. A reviewer must approve every
  disposition, including ones carried in folded source commits.
- **Merging requires it.** A red or missing required check blocks
  `gh pr merge`. With no bypass actor, `gh pr merge --admin` cannot get past it
  either.

## Workflow

Put a reviewed copy of `../scripts/verify-consolidation.sh` in the target
repository's `scripts/` folder through a trusted bootstrap before requiring
this workflow. The required job extracts the copy from the exact PR base into
runner temporary storage. The head checkout is Git data only: do not run its
scripts, local actions, build, or self-test in this job. Treat a missing base
verifier as failure, not permission to use the head copy.

Keep the workflow definition in a separately protected repository. The example
is for a public repository on a GitHub-hosted runner and does not use a merge
queue. Test proposed verifier changes with `--self-test` in a separate,
unprivileged PR job; that job cannot satisfy the required guard.

```yaml
name: Consolidation guard

on:
  pull_request:

concurrency:
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true

permissions:
  contents: read

jobs:
  consolidation-guard:
    runs-on: ubuntu-latest
    timeout-minutes: 15
    steps:
      - name: Check out head as data
        uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1
        with:
          repository: ${{ github.event.pull_request.base.repo.full_name }}
          ref: ${{ github.event.pull_request.head.sha }}
          fetch-depth: 0
          persist-credentials: false

      - name: Fetch pull request heads
        # Cherry-pick and revert sources can live only on deleted branches; their pull request refs remain.
        run: git fetch --no-tags origin '+refs/pull/*/head:refs/remotes/origin/pull/*'

      - name: Verify head history with the trusted base verifier
        shell: bash
        env:
          BASE_SHA: ${{ github.event.pull_request.base.sha }}
          HEAD_SHA: ${{ github.event.pull_request.head.sha }}
        run: |
          set -euo pipefail
          [[ "$BASE_SHA" =~ ^[0-9a-f]{40}$ && "$HEAD_SHA" =~ ^[0-9a-f]{40}$ ]]
          [[ "$(git rev-parse HEAD)" == "$HEAD_SHA" ]]
          git cat-file -e "$BASE_SHA^{commit}" || git fetch --no-tags origin "$BASE_SHA"
          tools=$(mktemp -d "$RUNNER_TEMP/consolidation-guard.XXXXXX")
          guard="$tools/verify-consolidation.sh"
          git show "$BASE_SHA:scripts/verify-consolidation.sh" > "$guard"
          [[ -s "$guard" ]]
          sources=$(bash "$guard" --discover --base "$BASE_SHA" "$HEAD_SHA")
          if [[ -z "$sources" ]]; then
            echo "No consolidation sources discovered in the checked head history."
            exit 0
          fi
          mapfile -t source_refs <<< "$sources"
          bash "$guard" --base "$BASE_SHA" "$HEAD_SHA" "${source_refs[@]}"
```

Notes on the choices:

- `ref: ${{ github.event.pull_request.head.sha }}` checks out the branch as
  pushed. The default pull request checkout is GitHub's synthetic merge with the
  base, whose own merge commit would be discovered as a fold.
- `fetch-depth: 0` brings full history for discovery and merge-base. Use the
  event's base SHA rather than the tip of a moving branch.
- Fetching every pull request head costs time in a large repository. Drop that
  step only if the repository never restores from deleted branches; an
  unresolvable source then fails the check with exit `2`, which is the safe
  direction.
- Keep this job read-only. Do not give it secrets or saved checkout credentials.
  If a merge queue is enabled, add an equivalent `merge_group` check for that
  event's revisions before requiring the workflow there.
- Repositories with specifications outside `for_*`/`when_*` folders pass
  `--spec-pattern` to the verifying invocation.

## Make the check required

Use an organization or enterprise ruleset with **Require workflows to pass
before merging**. Select the protected source repository and this specific
workflow, apply it to the target branch, and give merging identities no bypass.
Restrict changes to both the workflow and the base verifier to trusted owners.
A required job name alone does not establish that the named job came from this
workflow. If the ruleset is unavailable, require a check from a trusted external
integration and restrict the expected check source to that integration; do not
substitute a same-named job that the PR can define.

Before enabling enforcement, exercise the gate on a clean consolidation and
one with a known missing source change. Confirm that changing the PR's verifier
or workflow does not alter the required result.

## What discovery cannot see

Discovery reads only what history records. Work restored by copying files,
re-implemented by hand, or folded with a squash leaves no trace; preserve
history instead.
For such a branch, run the guard locally with explicit sources and post the
command and its result as a pull request comment, so the reviewer can repeat it.

A file a source added and the consolidation deliberately removes has no
trailer: the check stays red until the file is restored. Carry the source whole
and remove the file in its own pull request after the consolidation merges, so
the removal is reviewed as a change of its own.
