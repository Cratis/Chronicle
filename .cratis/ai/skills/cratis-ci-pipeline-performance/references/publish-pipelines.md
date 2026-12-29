<!-- cratis-ai-managed: skills/cratis-ci-pipeline-performance/references/publish-pipelines.md -->
# Publish and release pipelines

## Contents

- The release decision
- Manual release and batching
- Prereleases from pull requests
- Concurrency for publishing
- Publish from the tested artifacts
- Timeouts and permissions
- Speed without weakening the release

## The release decision

Use this when a release, package-publish or deploy workflow queues, loses runs,
or rebuilds what a pull-request run already built and tested. Release method and
assurance tiers belong to `cratis-governed-release-methodology`.

`cratis/release-action` works out the version from the single release label on the merged pull request and creates the GitHub release with the pull request description as its body. It decides in its main stage and creates the release in a post stage that runs only when the job succeeded, so the two cannot disagree.

Set an input only to change its default:

| Input | Default | Set it when |
| --- | --- | --- |
| `version` | empty | A real semantic version overrides PR and batch selection. See Manual release and batching for empty and placeholder behavior |
| `release-notes` | empty | A manual run supplies the notes; without notes GitHub's generated notes are used and no issue is closed |
| `tag-prefix` | `v` | Tags are not `v<version>` |
| `major-labels`, `minor-labels`, `patch-labels`, `no-release-labels` | `major`, `minor`, `patch`, `no-release` | The repository uses other label names (comma-separated) |
| `release-window` | `0` | Releases are batched: minutes from the oldest pending merge before everything pending is released. Needs a schedule and one concurrency group shared by every trigger |
| `hotfix-labels` | `hotfix` | Another label bypasses the window. A pending major blocks a hotfix release |
| `close-resolved-issues` | `true` | `false` stops closing the issues a bullet ends with as `(#n)` |
| `github-token` | the workflow token | Another identity must create the release |

Outputs: `should-publish`, `version`, `tag` (version with the prefix), `prerelease`, `isolated-for-pull-request`, `previous-version`, `pull-requests` (the numbers in a batched decision), `reason`, and on `already-released` also `released-version` and `released-tag`.

- Gate every pack, push and deploy job on `should-publish == 'true'`, and make them `needs` the release job so a run that lost a version race cannot publish.
- Pass `version` down as a job output; never work it out twice.

`should-publish` alone hides a lost release, because a skipped publish is green. Read `reason`:

| `reason` | Meaning | Act |
| --- | --- | --- |
| `release` | A release is being cut | Publish |
| `prerelease` | PR-derived artifact, or an explicit prerelease that also creates a GitHub release | Publish |
| `no-pull-request` | The commit was pushed straight to the branch | Nothing |
| `not-merged` | The pull request was closed unmerged | Nothing |
| `no-release` | The merged pull request carries the no-release label | Nothing |
| `dependabot` | Dependabot raised the pull request | Nothing |
| `already-released` | A release exists for this commit; a re-run | Nothing by default; publishing jobs may opt in to resume at `released-version` and must fail when it is empty |
| `no-prerelease-version` | An open pull request that yields no prerelease | Nothing |
| `placeholder-version` | A placeholder input outside a manual batch flush | Nothing |
| `batched` | Held for the release window | Nothing yet; not a publication |
| `nothing-pending` | A window run found nothing to release | Nothing |
| `no-label` | Merged with no release label: the release was lost | **Fail the workflow** |
| `error` | Version calculation failed, or more than one release label; failed closed | **Fail the workflow** |

Add one job that runs always and fails when `reason` is `no-label` or `error`. Failing on the other skip reasons would turn every direct push red.

Recovery of a release that ran wrongly (workflow-drift 403, a version collision, a pending major behind a hotfix) is in `cratis-release-notes`.

## Manual release and batching

- With a positive `release-window`, dispatch the publish workflow with no `version` or the `0.0.0` placeholder to release all pending changes immediately. An empty batch reports `nothing-pending`; a manual flush can include a pending major that blocks a hotfix-triggered batch.
- Outside manual batching, `0.0.0` is a no-op, not a request to infer a version. Without batching, leaving `version` empty uses the normal PR decision; a manual dispatch alone does not force a release.
- Pass a real semantic version to override selection. This requests artifacts and a GitHub release at the dispatch commit even for an explicit prerelease; `reason: prerelease` does not imply artifact-only. Pass `release-notes` for a manual replacement of a PR release; otherwise GitHub generates notes rather than reading the PR description.

## Prereleases from pull requests

A PR-derived prerelease publishes artifacts without creating a GitHub release.

| Pull request | Version | `isolated-for-pull-request` |
| --- | --- | --- |
| Head branch named after a version, `1.2.3` | `1.2.3-pr<number>.<short sha>` | `true`: the artifact belongs to that pull request alone |
| Head branch named after a prerelease, `1.2.3-alpha` | `1.2.3-alpha.<short sha>` | `false`: a channel shared by everything built from the branch |
| Neither, and the base branch is named after a version | As above, from the base branch | As above |
| Neither, and the pull request is a draft | `<latest release>-pr<number>.<short sha>` | `true` |
| Neither, and the pull request is open and not a draft | None; `should-publish` is `false` | |

Clean up isolated pull request artifacts when the pull request closes.

## Concurrency for publishing

```yaml
concurrency:
  group: publish-${{ github.repository }}
  queue: max
```

- Pull-request verification cancels superseded runs. Publish never does: a
  cancelled half-publish is worse than a queued one.
- A concurrency group holds one running and, by default, one pending run; a newer
  arrival replaces the pending one. `queue: max` keeps up to 100 pending runs in
  the group and processes them in order. Never combine it with
  `cancel-in-progress: true`, which stops a release half-way.
- Replacement only happens between runs of the same group, so read the group key.
  Merges into the default branch share one group: a push, a repository-wide key, or
  `github.ref` on a merged `pull_request` `closed` event, where `github.ref` is the
  base branch (for example `refs/heads/main`). A newer merge's pending run then
  replaces the older pending one unless `queue: max` is set. Only a `closed` event
  of an unmerged pull request keeps `refs/pull/N/merge`, a group of its own.
- A replaced pending run is lost work unless the run that replaces it covers the
  dropped run's full range and makes the same release decision. Only then may a
  workflow keep the single default pending slot, with a comment beside the
  `concurrency` block saying why. Otherwise keep `queue: max`.
- Existing `cratis/release-action` workflows that set `release-window` keep
  `queue: max`; their pending runs are not interchangeable:
  - A batched run collects the eligible merged pull requests into the default branch on
    first-parent history after the latest stable release tag (or the latest
    stable version tag when there is no stable release), up to and including the
    commit that triggered it.
  - A manual flush releases at once. A merge run that replaces it releases only
    when the oldest included merge has reached the window, or when a `hotfix`
    pull request is included and no `major` one is pending. Publication is
    delayed; the window does not restart.
  - A run whose target is already covered by the latest release reports
    `nothing-pending`. When that tag cannot be reached along first-parent
    history, or there is no tag and that history exceeds 250 commits, the action
    falls back to single pull-request selection, which can release nothing.
- Use one group shared by every trigger so version claims run one at a time.
- Groups are repository-scoped; this is not an organization-wide release lock.
- Check the symptom in the report: many cancelled publish runs under one group
  point at a replaced pending slot.

## Publish from the tested artifacts

A publish job that rebuilds can ship something different from what was tested,
and pays the build twice.

- Build once per publish run (per architecture where a native build differs),
  pack with `--no-build`, and publish exactly those packages and images.
- Share build output between jobs of the run as an artifact (see
  `build-once-and-shard.md`). Do not pull a pull-request run's artifact into a
  release: artifacts expire and belong to another commit.
- Build the way consumers' strictest CI builds (`Release`, analyzers on); a
  `--no-build` pack of a `Debug` build ships the wrong thing.
- When several services publish images from one build, build the image once,
  push it, and have the per-service jobs reuse it; compare the per-job pull time
  against rebuilding from the Docker cache.
- Keep a version resolved once in an early job and passed down as an output, so
  every job in the run packs the same version.

## Timeouts and permissions

- Publish and release jobs get a `timeout-minutes` like every job (the
  `github-actions` rule), sized from their measured duration with headroom.
- Grant `contents: write` or `packages: write` on the job that publishes, not on
  the workflow, and keep build jobs on `contents: read`.
- The job that runs the release action needs `contents: write` to create the
  release, and `issues: write` to close resolved issues. Without a `permissions:`
  block under read-only default permissions the run fails with a 403.
- Prefer OIDC trusted publishing to a long-lived registry API key where the
  registry supports it. See `security-and-pinning.md`.

## Speed without weakening the release

- Do not skip validation on the release path to save minutes; move other work off
  it instead (docs jobs, matrices already covered by schedule).
- Canary before promotion and recovery disposition are release-method questions;
  hand them to `cratis-governed-release-methodology`.
