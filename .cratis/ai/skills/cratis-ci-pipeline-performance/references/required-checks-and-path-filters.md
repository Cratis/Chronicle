<!-- cratis-ai-managed: skills/cratis-ci-pipeline-performance/references/required-checks-and-path-filters.md -->
# Required checks, path filters and merge queue

## Contents

- The hang
- Change detection and the aggregator
- Avoiding redundant runs
- Exact-head PR gate reconciliation
- Keeping required checks stable
- Merge queue

Use this when skipping work by changed path, when a pull request hangs on a check
that never reports, or when pull requests that pass alone break the default branch
together.

## The hang

A required status check that never reports blocks the merge forever. A workflow
that has a workflow-level `paths:` filter does not start when no path matches, so
its required check stays pending. A job skipped through `if:` or `needs` reports
`skipped`, which counts as passing. So: skip jobs, never whole required
workflows.

## Change detection and the aggregator

Use the repository's existing change detector and keep one always-run gate as
the required check. The usual shape is a cheap
`changes` job classifies affected inputs and the heavy jobs depend on its
outputs. Define the following contract before adding or narrowing a filter:

1. Classify the complete change set for the event. On pull requests, use the
   PR files API or a merge-base comparison against the actual target; on
   push, compare the before and after SHAs rather than only the last commit.
   If you cannot enumerate the full diff, run the full checks or fail closed.
2. Gate only jobs whose dependencies the classifier accounts for. Include
   build configuration, shared code and workflows where they affect the job.
3. List the classifier and every gated job in the required gate's `needs`.
   Set `if: always()` on the gate; fail on any unexpected result. A classifier
   must succeed and a job may be skipped only when the classifier said it
   was unnecessary. Do not accept a skipped prerequisite as ordinary success.
   `needs.*.result` covers direct dependencies only, so a green intermediary
   does not prove that its own dependencies ran or passed. Name the classifier
   and every required branch directly.
4. Keep the gate small: run it on an inexpensive eligible runner with a short
   `timeout-minutes`, and weigh the extra queue and startup time of a separate
   runner against the benefit of aggregating there.

```yaml
jobs:
  changes:
    runs-on: ubuntu-latest
    timeout-minutes: 5
    outputs:
      code: ${{ steps.classify.outputs.code }}
    steps:
      - uses: actions/checkout@<verified-full-sha> # <matching-release-tag>
        with:
          fetch-depth: 0
      - id: classify
        env:
          BASE_SHA: ${{ github.event.pull_request.base.sha }}
          HEAD_SHA: ${{ github.event.pull_request.head.sha }}
        run: |
          # Fail the classifier if the diff cannot be read; never default to code=false.
          changed=$(git diff --name-only "$BASE_SHA...$HEAD_SHA") || exit 1
          if printf '%s\n' "$changed" | grep -qvE '^docs/|\.md$|^$'; then
            echo "code=true" >> "$GITHUB_OUTPUT"
          else
            echo "code=false" >> "$GITHUB_OUTPUT"
          fi
  build:
    needs: [changes]
    if: needs.changes.outputs.code == 'true'
    runs-on: ubuntu-latest
    timeout-minutes: 30
    steps:
      - run: echo build and test
  gate:
    name: required-gate
    needs: [changes, build]
    if: always()
    runs-on: ubuntu-latest
    timeout-minutes: 5
    env:
      CHANGES: ${{ needs.changes.result }}
      CODE: ${{ needs.changes.outputs.code }}
      BUILD: ${{ needs.build.result }}
    steps:
      - run: |
          [ "$CHANGES" = success ] || { echo "classifier: $CHANGES"; exit 1; }
          if [ "$CODE" = true ]; then expected=success; else expected=skipped; fi
          [ "$BUILD" = "$expected" ] || { echo "build: $BUILD, expected $expected"; exit 1; }
```

The example classifies a pull request against its merge base (`BASE...HEAD`) and fails when the diff cannot be read; use the merge-base and before/after SHAs described above for other events. Check that a failing classifier fails the gate, and that a code change whose `build` is skipped also fails it.

Keep the check name unchanged. Verify a documentation-only PR, a code PR, and
a classifier failure before requiring the gate. Keep workflow-level `paths`
filters for workflows no required check depends on. For one event, do not
combine `paths` and `paths-ignore`; use `!` patterns in `paths` if needed.

## Avoiding redundant runs

On the shared Cratis runner pools, two events for the same feature-branch commit
consume capacity that another repository needs. Verify open pull requests through
`pull_request` and restrict push verification to the default branch:

```yaml
on:
  pull_request:
  push:
    branches: [main]
concurrency:
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: ${{ github.event_name == 'pull_request' }}
```

Use the repository's actual default branch. Keep publish/release/deploy workflows
separate and queue them without cancelling in-progress work. Cancellation stops obsolete
PR runs; it does not deduplicate `push` and `pull_request` events, whose refs differ.
Use change detection above to avoid unrelated heavy jobs without suppressing the
required aggregator. Retain any required `merge_group` trigger as described below.

Verify event deduplication with
`gh run list --workflow <workflow.yml> --commit <sha> --json event,headSha,status`:
a PR update should have one verification run for that workflow, not both a push
and a pull-request run. Check that a superseded PR run cancels, unrelated paths
skip heavy jobs, and the required aggregator still reports.

## Exact-head PR gate reconciliation

Use Arc's non-polling pattern when labels and description edits must refresh a required check but should not repeat the build:

- Mark code runs `[code]` and edit/label runs `[meta]`; use separate per-PR concurrency groups so editing a label does not cancel the build. Skip heavy work on metadata events, but keep policy and the required aggregator. Its metadata-only lookup reads the latest code run for the exact PR head SHA in the same repository and workflow. Only a completed `success` counts; missing, unfinished, cancelled, failed or unmarked code evidence does not. Never fall back to an earlier passing run.
- Use a trusted `workflow_run: completed` reconciler as a wake-up, not as proof of success. Serialize by head SHA without interrupting a writer. Check out the handler's trusted default-branch revision (`github.workflow_sha`), never PR code, and consume no triggering artifacts. Only the reconciler needs `actions: write` to request a rerun; the gate itself reads Actions metadata.
- Re-read the latest code and metadata runs and attempts from the API. Rerun **only** the current metadata `gate` job when its aggregation step passed, its exact-head lookup failed, and the matching code run is now green. Recheck that the pair and attempts have not changed and an open PR still points to that head and repository immediately before requesting the rerun. Use live PR heads rather than relying on the completion payload's sometimes-empty PR list.
- Wake up on metadata completions as well as successful code completions to close either finish order. If policy failed, the gate is already green, or the head was superseded, do nothing. Bound retries: Arc stops requesting reruns once the metadata run reaches attempt three. Do not poll or rerun the full build to repair a stale metadata verdict.

If the repository already uses the shared polling gate, see Composite actions in `shared-workflows.md`. Keep one implementation for the required verdict, not both.

## Keeping required checks stable

Branch protection matches check names. Renaming a job, changing a matrix key or
moving a job to another workflow removes the old check and leaves the rule waiting
on a name that no longer exists. When editing, list the check names before and
after the change and keep them equal, or update the protection rule in the same
step.

Never make a required check conditional on the thing it validates: release,
schema, migration and shared-library checks run on every pull request that can
affect them. If the filter must be wide to be safe, keep it wide.

## Merge queue

Fits when pull requests pass individually and break after merge (semantic
conflicts), and the cost of a broken default branch is higher than the extra
validation. It does not shorten CI; it adds a validation of the queued result.

```yaml
on:
  pull_request:
  merge_group:
    types: [checks_requested]
```

- The required workflows must run on `merge_group`, or the queue waits forever for
  a check that never appears.
- The aggregator must handle both events. For change detection on `merge_group`,
  compare against `github.event.merge_group.base_sha` instead of `HEAD^1`.
- Concurrency groups must keep merge-group runs apart from pull-request runs, and
  must not cancel a merge-group run for a newer pull-request push.
- Build concurrency, merge-group batching and the queue's own settings are
  separate controls; change them one at a time.
