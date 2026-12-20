---
name: cratis-ci-pipeline-performance
description: Use when a Cratis GitHub Actions workflow is slow, waits for runners, wastes runner minutes or keeps failing, rerunning or cancelling, or to stop Publish runs cancelling or dropping releases as merges cluster, or before adding a cache, shard, path filter, concurrency group, runner label or shared Cratis workflow. Also when pull-request CI should run only the .NET tests a change can reach with `cratis affected` (rollout, coverage maps, full-run triggers, mapped paths). Not for whether an expected run passed (use `cratis-engineering-ci-gates`), app runtime speed (use `cratis-performance-review`), release labels and notes (use `cratis-platform-prepare-release-pr`) or recovering a failed or missing release (use `cratis-release-notes`).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-ci-pipeline-performance/SKILL.md -->

# CI pipeline performance

## Contents

- What it is
- When to use it
- How a run spends time
- Default path
- Guardrails
- Capability catalog
- Verify
- References

## What it is

**Wall clock** follows the longest dependency chain through the required checks, including waits for runners. **Runner-minutes** sum execution time across jobs. A change can cut one and raise the other. Optimize the bottleneck: repeated failures, wasted superseded runs, queues, or work on the critical path.

Prefer thin callers of shared actions and workflows. Private repositories use shared runner pools; `cratis/release-action` controls publication.

## When to use it

| Situation | Use |
| --- | --- |
| A workflow is slow, queues, burns minutes, fails, reruns or cancels too often | This skill |
| Did this change's run pass; watch it by head SHA | `cratis-engineering-ci-gates` |
| The application, not the pipeline, is slow | `cratis-performance-review` |
| Release label and publishable pull request description | `cratis-platform-prepare-release-pr` |
| Publish runs cancel or replace each other and drop releases; diagnose and prevent it | This skill |
| Recover a release that already ran wrongly, failed or went missing | `cratis-release-notes` |
| Release assurance | `cratis-governed-release-methodology` |

Follow the `github-actions` rule for timeouts, concurrency,
runner routing, pinning and publish gating; this skill explains the levers behind it.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

The CI mechanisms here are not application SDK APIs. Examples use illustrative names.

## How a run spends time

- Every job pays runner startup, checkout and setup. Cluster pods are ephemeral; caches and artifacts carry outputs forward. Fan-out beyond a pool's capacity queues. Route by job weight using labels; GitHub cannot infer the weight.
- Skipping a workflow can leave a required check pending; skipping a job can report green. A release can also skip green, and an empty test filter can exit successfully. Check expected work, not just exit status.
- `push` and `pull_request` start separate runs. Within one concurrency group a newer run replaces a pending run unless the queue is extended. Keep release queues separate from cancellable verification.
- Shared caches restore on PRs; save from trusted default-branch runs. Stable keys and paths enable reuse.

## Default path

1. **Measure.** From this skill's directory run
   `bash scripts/ci-timings.sh --repo OWNER/REPO --workflow ci.yml` (needs `gh`
   authenticated for the repository, and `jq`). Compare populations with `--branch`
   and `--event`; default-branch and pull-request runs behave differently. Exit `3`
   or `4` is an unknown, not a clean workflow: say the measurement was not made.
   Without `gh` access, read the YAML, label the result **static-only analysis** and
   rank findings as hypotheses to measure later.
2. **Classify.** The report prints wall clock and runner-minutes separately and a
   one-line class:

   | Class | Hint threshold | First lever |
   | --- | --- | --- |
   | failure-bound | failed or rerun >= 15% of completed runs | Flaky and hung jobs; fail fast |
   | cancel-bound | cancelled >= 20% | Cheap gate first, path filters, smaller PR matrix |
   | queue-bound | median longest job wait >= 25% of wall | Fewer, bigger jobs; runner routing |
   | execution-bound | none of the above | Build once and shard; caching; affected tests |

   Thresholds are a hint, and several classes can hold at once (extras follow the
   primary class).
3. **Find the critical path** over the required checks. Only work on that chain
   shortens wall clock; shaving a parallel sibling does not.
4. **Rank.** Estimate minutes per day as saving per run times runs per day, and take
   the top one to three items.
5. **Apply one lever** from the catalog, preferring an existing shared block to a new
   local step, and read the lever's reference first.
6. **Verify** as below.

## Guardrails

- Keep release, schema, migration, analyzer and shared-library checks on the path they gate. Moving them to a schedule needs owner approval.
- Merging parallel jobs may save setup while increasing wall time. Report both metrics and change one lever at a time.
- Ask runner owners about capacity, scale sets and plan limits; do not work around them in YAML.
- Keep pinning, minimal permissions, untrusted-code isolation and cache safety.

## Capability catalog

### Measurement script

| Option | What, when |
| --- | --- |
| `--repo OWNER/REPO`, `--workflow FILE_OR_NAME` | Required: the repository and the workflow file (`ci.yml`) or display name |
| `--limit N` | Runs to list, newest first (default 50); raise for low-traffic workflows |
| `--jobs N` | Successful first-attempt runs whose job and step timings are fetched (default 10) |
| `--branch B`, `--event E` | Restrict to one branch or one trigger event |
| `--self-test`, `--help` | Run on bundled fixtures without network or `gh` to prove the script works; print usage |
| Exit codes | `0` report, `2` usage, `3` no runs or no data, `4` missing `gh`/`jq` or not authenticated |

### Levers

| Lever | Fits | Default | Reference |
| --- | --- | --- | --- |
| Build once, shard the tests | Execution-bound; serial build and test, or jobs that each rebuild | One job builds and uploads; shards download and run the built specs; assert every shard ran tests | `build-once-and-shard.md` |
| Fewer, bigger jobs | Queue-bound; many short jobs each paying setup | Merge siblings that share a setup; keep shards only where work repays a start | `build-once-and-shard.md` |
| Compile once, analyze once | One push compiles the same code several times | Exactly one build per build tuple owns the analyzers, in a parallel required job; the rest build without them | `build-once-and-shard.md` |
| Affected tests | Compatible xUnit lanes mostly run tests the change cannot reach | Start at `project` level with a fail-closed guard or independent full-test fallback | `affected-tests.md` |
| Dependency caching | Measurable restore or install steps | Shared `dotnet-cache` and `yarn-cache`, lock files, immutable installs | `caching.md` |
| Docker layer cache | Image builds that repeat unchanged layers | Build-push action with a `gha` cache and its own `scope` per image and platform | `caching.md` |
| Path filters with an aggregator | Cancel-bound; documentation-only changes | A change classifier gates heavy jobs; one `if: always()` aggregator is the only required check | `required-checks-and-path-filters.md` |
| Event deduplication | Feature-branch commits verified twice | `pull_request` for open PRs, `push` only on the default branch | `required-checks-and-path-filters.md` |
| Cancel superseded PR runs | Cancel-bound | Group by workflow and ref; `cancel-in-progress` on pull requests only | `required-checks-and-path-filters.md` |
| Release queue | Merges in quick succession lose or delay releases | One constant group with `queue: max`; never cancel a publish | `publish-pipelines.md` |
| Publish from tested artifacts | Release workflows that rebuild what was tested | Build and pack once, publish exactly those packages | `publish-pipelines.md` |
| Fail fast on cheap gates | Failure- and cancel-bound | Format, lint and unit checks first; expensive legs `needs` them | `flaky-and-hung-jobs.md` |
| Expensive matrix off the PR path | Wide OS or framework matrices | Full matrix on schedule and manual runs, with an owner who reads failures; one representative leg on PRs | — |
| Bound, diagnose, quarantine | Failure-bound; hung or flaky jobs | A timeout on every job, hang dumps, retry only a diagnosed flake, quarantine with an issue | `flaky-and-hung-jobs.md` |
| Merge queue | Passing PRs break each other after merge | `merge_group` trigger; aggregator handles both events | `required-checks-and-path-filters.md` |
| Cores per job before job count | Uniformly slow jobs | Check cores and memory limit before sharding; request capacity with evidence | `runner-sizing-and-images.md` |
| Runner routing | Queue-bound or wrong-weight jobs | Light guards on `cratis-arc-small`, heavy work on `cratis-arc`, public PRs hosted | `runner-sizing-and-images.md` |
| Images and runner contents | Jobs pulling unused images or installing tools per run | Pull only what the job uses; bake tools into the runner image; publish stays cold | `runner-sizing-and-images.md` |
| Hidden test setup | Test step time far above reported test time | Profile the test host; fix per-class setup upstream instead of sharding it | `test-setup-cost.md` |
| Test a guarantee where it can break | Suites re-testing a dependency | Run upstream, on a pin change or nightly; keep one check of each guarantee | `test-setup-cost.md` |
| Skip a repeated scheduled run | A schedule re-verifying a commit that already passed | `skip-if-already-ran` | `shared-workflows.md` |
| Label and edit runs build nothing | PR runs triggered only by a label or body edit | Reuse the exact head's code verdict. For Arc's non-polling pattern, see Exact-head PR gate reconciliation in [required checks](references/required-checks-and-path-filters.md); existing polling callers use `pr-code-run-gate` | |
| Trim/AOT diagnostic ratchet | Arc changes that affect trim or AOT diagnostics | Build with `CratisAotAnalysis`, reject new diagnostics or suppressions and lock in improvements | [Arc ratchets](references/trim-and-aot-ratchets.md) |
| Published acceptance ratchet | Arc changes that affect published hosts | Run the published variants and validate the full TRX against tracked outcomes | [Arc ratchets](references/trim-and-aot-ratchets.md) |
| Spread schedules | Same-minute bursts starve shared runners | A repository-specific minute, never minute zero or a copied cron | rule |

### Workflow controls

| Control | What, when |
| --- | --- |
| `concurrency.group` + `cancel-in-progress` | Cancel superseded verification; true only for pull requests |
| `concurrency.queue: max` | Release and publish groups: keep up to 100 pending runs in order; omit `cancel-in-progress` |
| `timeout-minutes` | Every job, sized to its tier, so a hang cannot hold a runner for hours |
| `needs` + `if: always()` | The required aggregator inspects every direct dependency's result |
| `on.<event>.paths` / `paths-ignore` | Only on workflows that are not required checks; required ones skip jobs instead |
| `merge_group` | Required workflows in a repository that uses a merge queue |
| `strategy.fail-fast: false` | Shard matrices, so one failing shard does not hide the others |
| Artifact upload and download | Hand one build's output to shard and publish jobs |
| `permissions` | Least privilege per job; caches and artifacts never cross into untrusted runs |

### Cratis runners

| Label or control | Use |
| --- | --- |
| `cratis-arc` | Private-repository builds, specs, audits, deployments and Docker work |
| `cratis-arc-small` | Script and API guards; no Docker daemon, container actions, services or Testcontainers |
| `cratis-arc-release` | Release jobs that must not wait behind pull-request CI; only where the runner owners assigned it |
| GitHub-hosted | Public-repository pull-request jobs; Windows and macOS |
| `vars.RUNNER_GATE` | Reroute a light job without editing the workflow; a direct `runs-on` expression takes one label |
| `vars.RUNNER_FORCE` | Reroute a heavy job; a direct `runs-on` expression takes one label |
| `RUNNER_FORCE_UNTIL` | Expire the force after the inclusive UTC date, only through the selector |
| `METAL_OFF` | Set a nonempty value to pause automatic metal routing without overriding explicit choices |
| `determine-runner` | Use for dynamic weight or a label list; set `runs-on` from `fromJSON` of its `runner` output. See Budget and routing for inputs and outputs |
| `runner-guard` | Infrastructure's static private-runner, retention and Pulumi policy checks |
| `metal-watchdog` | Detect a first-attempt metal queue stall with no online runner and request cancellation |
| `metal-rerun` | Recover a verified watchdog cancellation or a qualifying lost-runner failure; not a test retry |

### Shared composite actions

Used as a step: `uses: Cratis/Workflows/.github/actions/<name>@<ref>`.

| Action | What, when |
| --- | --- |
| `dotnet-cache` | One NuGet cache per repository: `mode` (`auto`, `restore`, `save`), `key-prefix`, `key-files`, `path`, `exclude`, `prune-on-miss` |
| `yarn-cache` | The same for the Yarn cache, never `node_modules`: `working-directory`, `path`, `key-prefix`, `mode` |
| `skip-if-already-ran` | Output `skip` when this workflow already passed for the commit: `events`, `sha`, `token`; also `previous-run-url` |
| `pr-code-run-gate` | Fails a label or edit run unless the code run of the same head passed: `head-sha`, `workflow-file`, `code-marker`, `timeout-seconds`, `poll-seconds`, `token` |
| `affected-cli` | Installs an exact Cratis CLI `version` for `cratis affected`; output `path` |
| `pulumi-guarded` | Runs one Pulumi command and withholds secret-bearing output: `command`, `stack-name`, `work-dir`, `args`, `output-file` |

Both cache actions output `cache-hit`, `matched-key`, `key` and `mode`.

### Shared reusable workflows

Called as a job: `uses: Cratis/Workflows/.github/workflows/<name>.yml@<ref>`.

| Workflow | What, when |
| --- | --- |
| `verify-pull-request-policy` | Release notes and work records in one read-only job; release labels checked only on PRs into `main`. Require an equivalent release-label gate on any other release target |
| `workflow-lint` | actionlint, optional shellcheck and a zizmor audit on every workflow change |
| `check-public-runners` | Public repositories: fails when a pull-request job resolves to a self-hosted runner |
| `docker-cleanup-gate` | Fails when Docker cleanup is not scoped to its own run |
| `affected-tests` | Select and run on PRs, refresh maps on the default branch. Require independent verification of selection and execution or a separate full-test fallback |
| `update-packages` | Updates and builds dependencies, then pushes or opens a pull request |
| `close-superseded-bump-pulls` | Closes dependency-bump pull requests a newer one superseded |
| `cleanup-pr-artifacts` | Deletes the package versions published for one pull request |
| `trigger-documentation-build` | Dispatches the documentation site build |
| `verify-ai-corpus-impact` | Requires one corpus-impact decision on PRs touching configured paths |
| `verify-discoverability` | Audits a built static site for search discoverability |
| `verify-no-work-records` | Standalone work-record gate when not running policy; set `runs-on` for private repositories |
| `verify-release-notes` | Standalone notes gate for existing callers; new callers use the policy workflow |
| `verify-release-intent` | Standalone label gate for existing callers; new callers use the policy workflow when targeting `main` |

Pass `runs-on` for existing private-runner routes where the workflow accepts it.
Where accepted, set `workflows-ref` equal to the ref in `uses:`.

### Release decision

`cratis/release-action` normally reads the single release label of the merged pull request. Manual dispatch can flush a configured batch or request an explicit GitHub release; a PR-derived prerelease publishes only artifacts.
Inputs: `version`, `release-notes`, `tag-prefix`, `major-labels`, `minor-labels`,
`patch-labels`, `no-release-labels`, `hotfix-labels`, `release-window` (batched
releases), `close-resolved-issues`, `github-token`. Outputs: `should-publish`,
`version`, `tag`, `prerelease`, `isolated-for-pull-request`, `previous-version`,
`pull-requests`, `reason`. Gate every publish job on `should-publish`, and fail the
workflow when `reason` is `no-label` or `error`. Each reason and input is in
`publish-pipelines.md`.

### Affected tests

| Command | What, when |
| --- | --- |
| `cratis affected select` | Decides what to run and writes the report: `--from`, `--to`, `--mode` (`pr`, `merge`, `nightly`), `--level` (`project`, `test`), `--run-all`, `--no-discovery`, `--framework`, `--configuration`, `--report-directory` |
| `cratis affected run` | Selects, then runs; in `merge` mode refreshes the coverage maps: adds `--results-directory`, `--collector`, `--parallelism`, `--projects` |
| `cratis affected projects` | Lists test projects to split a merge-time run across jobs: `--to` |
| `cratis affected replay` | Measures the selection on merged history: `--branch`, `--count`, `--failures`, `--report-directory` |

`.cratis/affected.json` tunes triggers, project roles, file policies, granularity,
attribution and rollup. See Configuration and Commands in `affected-tests.md` for every key and the global CLI flags. Use a separate required lane for tests the affected runner cannot execute; use path filters and sharding there if useful.

## Verify

1. Re-run the same `ci-timings.sh` command after at least as many new runs as the
   baseline sampled; say so when fewer exist.
2. Report expected against measured savings, wall and runner-minutes separately, and
   whether the class moved. A saving not measured is labelled expected.
3. Run `actionlint` and `zizmor` on every edited workflow when installed. Pass is exit
   `0` with no findings; a tool not installed is reported as not run, not as clean.
4. Compare required check names before and after; a renamed job or matrix key
   silently removes a required check.
5. Ship the workflow change as `no-release`.

Diagnose a failing required check before optimizing it.

## References

- [build-once-and-shard](references/build-once-and-shard.md): sharing one build across jobs, splitting tests, merging jobs, analyzer ownership.
- [caching](references/caching.md): adding or changing a dependency, Docker or build cache.
- [required-checks-and-path-filters](references/required-checks-and-path-filters.md): path filters, the aggregator, event deduplication, `merge_group`.
- [publish-pipelines](references/publish-pipelines.md): a release or deploy workflow queues, drops runs or rebuilds; release action inputs, outputs and reasons.
- [flaky-and-hung-jobs](references/flaky-and-hung-jobs.md): runs fail, hang or are rerun.
- [test-setup-cost](references/test-setup-cost.md): test steps outlast reported test time, tests duplicate a dependency's suite, compiles repeat per push.
- [runner-sizing-and-images](references/runner-sizing-and-images.md): choosing runners, sizing parallelism, uniformly slow jobs, images, tools, warm workspaces.
- [security-and-pinning](references/security-and-pinning.md): a change touches actions, permissions, triggers or caches.
- [affected-tests](references/affected-tests.md): a .NET pull-request lane mostly runs tests the change cannot reach.
- [shared-workflows](references/shared-workflows.md): before adding a cache, gate, policy or maintenance job; each shared block's inputs and caller rules.
- Run `scripts/ci-timings.sh` for measurements. Change its fixtures only together with the matching self-test expectations.
