<!-- cratis-ai-managed: skills/cratis-ci-pipeline-performance/references/required-checks-and-path-filters.md -->
# Required checks, path filters and merge queue

## Contents

- The hang
- Change detection and the aggregator
- Avoiding redundant runs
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
the required check. Arc's pull-request workflow follows this pattern: a cheap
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
