<!-- cratis-ai-managed: skills/cratis-ci-pipeline-performance/references/shared-workflows.md -->
# Shared Cratis workflows and actions

## Contents

- How they are consumed
- Composite actions
- Policy and gate workflows
- Test, maintenance and housekeeping workflows
- Rules for callers

## How they are consumed

Cratis repositories do not copy CI logic; they call it from the shared `Cratis/Workflows` repository with a thin caller. Prefer an existing shared block to a new local step, and change behavior in the shared block so every repository gets it. Read the block's own inputs before calling it; the tables list what a caller normally sets.

- A reusable workflow is called as a job: `uses: Cratis/Workflows/.github/workflows/<name>.yml@<ref>`.
- A composite action is a step: `uses: Cratis/Workflows/.github/actions/<name>@<ref>`.
- A private repository passes its self-hosted runner label as `runs-on` (every workflow below takes it except `verify-release-intent` and `trigger-documentation-build`, which stay hosted); a public repository keeps pull-request jobs on hosted runners.
- Where the workflow takes `workflows-ref`, set it to the same ref as `uses:`.

## Composite actions

| Action | Use | Inputs a caller sets |
| --- | --- | --- |
| `dotnet-cache` | One NuGet package cache key and path list for every workflow in the repository. Pull requests only restore; the cache is saved from the default branch, schedule and manual runs | `key-prefix` (bump to start fresh), `key-files`, `path`, `exclude`, `mode` (`auto`, `restore`, `save`), `prune-on-miss` |
| `yarn-cache` | The same for the Yarn package cache; never `node_modules` | `working-directory`, `key-prefix`, `path`, `mode` |
| `skip-if-already-ran` | Tells a job that this workflow already succeeded for the same commit, so a scheduled run does not repeat it. Outputs `skip` and `previous-run-url`; an API error means do not skip | `events` (default `schedule`), `sha`, `token` (actions read; the workflow token by default) |
| `pr-code-run-gate` | On label and edit events, whose own run builds nothing, waits for the code run of the same head commit and fails unless it succeeded, so a required check is never green for a commit that was not built. The caller ends the run name of code runs with the marker | `head-sha`, `workflow-file` (default `pull-requests.yml`), `code-marker` (default `[code]`), `timeout-seconds`, `poll-seconds`, `token` (actions read) |
| `pulumi-guarded` | Runs one Pulumi command and withholds output that carries key, certificate or token material. Secret-revealing commands and flags are refused | `command`, `stack-name`, `work-dir`, `args`, `output-file` |
| `affected-cli` | Installs an exact Cratis CLI version for `cratis affected`. A range or `latest` is refused | `version`, `sdk-version` (setup-dotnet `dotnet-version` output) |

Both cache actions report `cache-hit`, `matched-key`, `key` and `mode`.

## Policy and gate workflows

| Workflow | Checks | Inputs a caller sets |
| --- | --- | --- |
| `verify-pull-request-policy` | In one read-only job: the description is publishable release notes, exactly one release label on pull requests into `main`, no tracked AI work records, and a warning when the notes drift from the diff. This is the required `policy / verify` check | `release-intent` (default on), `extra-allowed` (more root-level Markdown names), `extra-allowed-paths` (more documentation folders), `agent-authors` and `require-agent-trace` (listed logins end the body with an agent trace marker; warn, or fail when required) |
| `verify-no-work-records` | Only the work-record gate, for a repository that does not run the policy workflow | `runs-on` (set a self-hosted label for a private repository), `extra-allowed`, `extra-allowed-paths` |
| `workflow-lint` | actionlint on the caller's workflows, optional shellcheck, and a zizmor security audit | `zizmor` and `permissions` (`report`, `blocking`, `off`), `shellcheck`, `extra-files`, `runs-on`, `workflows-ref` |
| `check-public-runners` | In a public repository, fails when a pull-request job resolves to a self-hosted runner | `runs-on`, `workflows-ref` |
| `docker-cleanup-gate` | Fails when Docker cleanup in a workflow is not scoped to its own run | `runs-on` |
| `verify-ai-corpus-impact` | On a pull request touching the configured paths, requires exactly one label: `ai-corpus: tracked` (linked to an issue or pull request in the corpus repository) or `ai-corpus: none` (with a `Corpus impact: none - <reason>` comment). Drafts and Dependabot are skipped. Call it from `pull_request` events only | `paths` (required), `exclude-paths`, `corpus-repository`, `runs-on` |
| `verify-discoverability` | Audits a built static site for search, answer-engine and generative discoverability; findings go to the job summary | `site-path`, `base-url` (both required), `fail-on` (`none` reports only, `error` fails), `ignore`, `build-command`, `node-version`, `runs-on` |
| `verify-release-notes`, `verify-release-intent` | The single gates the policy workflow combines, kept for existing pinned or hand-maintained callers; new callers use `verify-pull-request-policy` | Release intent none; release notes `runs-on`, `agent-authors`, `require-agent-trace` |

The caller of the policy workflow grants `contents: read` and `pull-requests: read`, triggers on the pull request events that change the body or labels as well as the code, and is named so the check reads `policy / verify`. The release-intent check requires a `pull_request` event targeting the literal branch `main`. On another default or release branch, require an equivalent gate that checks the actual target; the policy workflow can pass without checking labels there. For local PR checks see `cratis-commits-and-pull-requests`.

The work-record gate rejects, anywhere in tracked files: anything in the `.ai-work` folder, agent runtime state, an unlisted all-capitals Markdown file in the repository root, session files (handover, prompt, session, next-session names), and plan, design, report or status files outside a documentation folder. Documentation folders are `decisions`, `Documentation`, `docs`, `Knowledge`, `evidence`, `governance` and any `templates` folder; `vendor` is skipped.

## Test, maintenance and housekeeping workflows

| Workflow | Does | Inputs a caller sets |
| --- | --- | --- |
| `affected-tests` | Selects and runs compatible xUnit projects on pull requests, refreshes maps on the default branch, and runs the full lane on schedule. See In a workflow in `affected-tests.md` before requiring it | `cli-version` (exact, required), `level`, `mode` (`auto` from the event, or `pr`, `merge`, `nightly`), `framework`, `configuration`, `global-json-file`, `dotnet-version` (extra SDKs), `node-version`, `prepare-command`, `split-merge` (one merge-time job per test project), `parallelism`, `collector`, `collector-version`, `merge-timeout-minutes`, `run-all-label` (default `run-all-tests`), `base-ref` and `map-branch` (trial the selection or the map refresh off the default branch), `runs-on`, `workflows-ref`, secret `map-token` (an identity that may push to a protected default branch) |
| `update-packages` | Updates NuGet, npm, Gradle and Mix packages, builds to prove nothing broke, then publishes | `publication-mode` (`direct` pushes to the default branch and needs a bypass identity where it is protected; `pull-request` opens a pull request from a run-owned branch and never merges), `pull-request-label`, `nuget-package-exclusions` and `npm-package-exclusions` (setting one replaces its default exclusion, so list the default too), `node-version`, `java-version` (Gradle JDK), `post-update-command` (trusted command after updates, before builds), `runs-on`; optional secrets `PAT_WORKFLOWS` (pass `${{ secrets.PAT_WORKFLOWS \|\| github.token }}`) and `AUTOMATION_APP_PRIVATE_KEY` (with the `CRATIS_AUTOMATION_APP_ID` variable, both or neither) |
| `close-superseded-bump-pulls` | Closes dependency-bump pull requests a newer one superseded | `branch-prefixes`, `authors`, `dry-run`, `runs-on`, `workflows-ref` |
| `cleanup-pr-artifacts` | Inventories and deletes the package versions published for one pull request | `pull_request`, `runs-on`; secrets `PAT_WORKFLOWS` (required), `PACKAGE_CLEANUP_TOKEN` (optional classic token for package deletion) |
| `trigger-documentation-build` | Dispatches the documentation site build | `repository`, `event-type`; secret `PAT_DOCUMENTATION` (required) |

## Rules for callers

- Pin by the ref the repository's other callers use, and never a pull request head ref. Where a block takes a tool version (`cli-version`, the CLI `version`), give an exact version so a tool release cannot change every repository at once.
- Grant the caller job at least the permissions the called jobs declare; a reusable workflow cannot raise them. `affected-tests` needs `contents: write` (it commits the maps) and `packages: read`; `update-packages` with the workflow token needs `contents: write` and `publication-mode: direct`; the default `pull-request` mode refuses it and needs the automation App or a `PAT_WORKFLOWS` PAT.
- Do not re-implement a shared block locally to change one detail; add an input upstream.
- A gate that reads workflows belongs on every change to `.github/workflows/**`.
