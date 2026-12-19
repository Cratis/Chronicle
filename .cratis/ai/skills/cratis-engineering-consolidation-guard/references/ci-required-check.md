<!-- cratis-ai-managed: skills/cratis-engineering-consolidation-guard/references/ci-required-check.md -->
# Consolidation guard as a required CI check

## Contents

- What the check establishes
- Workflow
- Make the check required
- Reviewer source reconciliation

## What the check establishes

- **It runs on every pull request.** A workflow-level `paths` filter can leave a
  required check pending. Run discovery in the job; an empty result skips
  automated verification, not reviewer reconciliation.
- **It checks recorded sources.** `--discover` reads non-first merge parents
  not in the base, `cherry-pick -x` lines and standard revert-of-revert messages.
  It does not know which sources were intended. Green means no automated
  findings or no discovered sources, not that every original change survived.
- **It fails on any nonzero verifier status.** An unresolved source is not a
  pass. If a cherry-pick names a commit the checkout cannot resolve, make that
  commit available under an authorized fetchable ref. No trailer clears it.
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
is for a public repository on a GitHub-hosted runner, with first-parent merge
re-lands and no merge queue. Test proposed verifier changes with `--self-test`
in a separate, unprivileged PR job; it cannot satisfy the required guard.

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
        uses: actions/checkout@<verified-full-sha> # <matching-release-tag>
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
          bash "$guard" --self-test
          sources=$(bash "$guard" --discover --base "$BASE_SHA" "$HEAD_SHA")
          if [[ -z "$sources" ]]; then
            echo "No consolidation sources discovered between $BASE_SHA and $HEAD_SHA ($(git rev-list --count "$BASE_SHA..$HEAD_SHA") commits inspected)."
            exit 0
          fi
          mapfile -t source_refs <<< "$sources"
          printf 'Discovered consolidation sources:\n'
          printf '  %s\n' "${source_refs[@]}"
          # Use the landed tree, not its topic parent, for first-parent re-lands.
          for i in "${!source_refs[@]}"; do
            if [[ "${source_refs[i]}" =~ ^([0-9a-f]{7,40})\^1\.\.([0-9a-f]{7,40})\^2$ &&
                  "${BASH_REMATCH[1]}" == "${BASH_REMATCH[2]}" ]]; then
              merge=${BASH_REMATCH[1]}
              source_refs[i]="$merge^1..$merge"
            fi
          done
          printf 'Verified ranges and tips:\n'
          printf '  %s\n' "${source_refs[@]}"
          result=0
          bash "$guard" --base "$BASE_SHA" "$HEAD_SHA" "${source_refs[@]}" \
            > "$tools/report" 2> "$tools/errors" || result=$?
          cat "$tools/report"
          cat "$tools/errors" >&2
          if (( result != 0 )); then exit "$result"; fi
          [[ ! -s "$tools/errors" ]]
          grep -Eq '^Checked [1-9][0-9]* source\(s\), [1-9][0-9]* path\(s\), [0-9]+ commit\(s\) compared; 0 finding\(s\)\.$' "$tools/report"
```

Notes on the choices:

- `ref: ${{ github.event.pull_request.head.sha }}` checks out the branch as
  pushed. The default pull request checkout is GitHub's synthetic merge with the
  base, whose own merge commit would be discovered as a fold.
- `fetch-depth: 0` brings full history for discovery and merge-base. Use the
  event's base SHA rather than the tip of a moving branch.
- `--self-test` plants known losses in a scratch repository and fails unless the
  trusted verifier finds every one, so a broken verifier cannot pass unnoticed.
  When a PR changes `scripts/verify-consolidation.sh`, also run
  `bash scripts/verify-consolidation.sh --self-test` on that candidate in a
  separate read-only job without secrets. It shows whether the change breaks the
  verifier, but never replaces the trusted base verifier's verdict.
- Print the discovered list and the actual verification arguments. The wrapper
  maps a discovered `M^1..M^2` to `M^1..M`; both trees matter because `M`
  includes the merge resolution. Reviewers must confirm the original revert
  used the first parent. For a different mainline, require a trusted check of
  that parent-to-merge range; do not accept this first-parent result instead.
- Keep repeated tips in verification. They can inflate the specification
  ratchet; the reviewer audits and deduplicates the spec paths before accepting
  a delta trailer. Never drop an older tip or automatically waive the shortfall.
- For a nonempty source list, require a clean summary with nonzero paths and
  no diagnostics. Still inspect both `review:` and `unclassified change` notes.
- Fetching every pull request head costs time in a large repository. Drop that
  step only if the repository never restores from deleted branches; an
  unresolvable source then fails the check with exit `2`, which is the safe
  direction.
- Pin `actions/checkout` to the full commit SHA of the release you intend,
  resolved with `gh api repos/actions/checkout/commits/<tag> --jq .sha`; a tag
  can be moved to other code, a SHA cannot.
- Keep this job read-only. Do not give it secrets or saved checkout credentials.
  If a merge queue is enabled, add an equivalent `merge_group` check for that
  event's revisions before requiring the workflow there.
- If the default selector does not cover the repository's specs, configure a
  trusted `--spec-pattern` in the verifying invocation. Validate it against
  known tracked spec and non-spec paths and fail on a regex error or unexpected
  zero matches; the verifier's count can silently be zero. See Specification
  path audit in the verification details.

## Make the check required

Use an organization or enterprise ruleset with **Require workflows to pass
before merging**. Select the protected source repository and this specific
workflow, apply it to the target branch, and give merging identities no bypass.
Restrict changes to both the workflow and the base verifier to trusted owners.
Require reviewer approval as well; the automated check cannot reconcile intent.
A required job name alone does not establish that the named job came from this
workflow. If the ruleset is unavailable, require a check from a trusted external
integration and restrict the expected check source to that integration; do not
substitute a same-named job that the PR can define.

When renaming or replacing the required workflow, or changing the trusted
integration, configure the new requirement and prove it on clean and
planted-loss PRs before retiring the old one, so no branch is left unprotected.

Before enabling enforcement, exercise the gate on a clean consolidation and
one with a known missing source change. Include a re-land with shipped merge
resolution changes and a repeated fold with overlapping specs. Confirm that
changing the PR's verifier or workflow does not alter the required result.

## Reviewer source reconciliation

Before approving the exact head, inventory the intended PRs, folded tips and
restored commits or landed ranges from the consolidation plan and original PRs,
independently of discovery. Compare those identities with the job's discovered
list and verified arguments. A green empty discovery is acceptable only when
there is no consolidation to verify; block a known consolidation with empty,
missing, extra or mismatched sources, even if CI is green.

Copying files, squashing or editing away Git's provenance messages can leave
no discoverable record. If that happens, use explicit sources to diagnose the
candidate locally and post the audit and command as a PR comment. Repair the
record and rerun the required check before approval; a comment alone does not
clear a discovery mismatch.

A file a source added and the consolidation deliberately removes has no
trailer: the check stays red until the file is restored. Carry the source whole
and remove the file in its own pull request after the consolidation merges, so
the removal is reviewed as a change of its own.
