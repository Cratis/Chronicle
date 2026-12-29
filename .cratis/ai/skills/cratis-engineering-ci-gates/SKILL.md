---
name: cratis-engineering-ci-gates
description: Use when choosing local checks that match CI, running or configuring the Cratis quality gate, waiting for the exact CI run of a pushed head, or diagnosing, rerunning or cancelling that run. Not for assembling a release candidate (use cratis-engineering-release-trains) or making workflows faster (use cratis-ci-pipeline-performance).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh). The quality-gate runner needs bash and jq.
---
<!-- cratis-ai-managed: skills/cratis-engineering-ci-gates/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Run the gate once, then watch the exact run

## Contents

- What a gate is
- When to use this skill
- How the quality gate behaves
- Default path
- Capability catalog
- What breaks
- How it is proven

## What a gate is

A gate is a check whose exit status decides whether a change moves on. There
are two kinds:

- **Local gates** are derived from the repository's CI workflows and run on the
  final state before an authorized push.
- **Required CI checks** run on the pushed head and must pass before merge.

CI is the final confirmation, never the feedback loop: do not push to find out
whether something compiles or passes. Operate checks here; do not redesign
workflows. A request to verify does not authorize a push. A `no-release` label
never waives a required check.

## When to use this skill

Use it for one repository and one candidate head. This engineering workflow has
no application SDK or language references. Hand off instead when:

- Assembling finished branches into one candidate: `cratis-engineering-release-trains`.
- Serial merge turns across parallel lanes: `cratis-orchestration-merge-gates`.
- A consumer must prove an unreleased upstream fix: `cratis-engineering-local-cross-repo-verification`.
- Workflows are slow, queue or waste runner minutes: `cratis-ci-pipeline-performance`.
- Pull request description, labels and the `policy / verify` check: `cratis-commits-and-pull-requests`; platform release notes: `cratis-platform-prepare-release-pr`.
- Commissioning another review round: `cratis-engineering-review-rounds`.
- Authorized delivery (commit, push, pull request): rule `local-verification-and-delivery` (`cratis/engineering`).

## How the quality gate behaves

The installed corpus ships a quality-gate runner. Its gates are data: an
ordered list of commands selected by relevant changes. Do not assume a gate
is read-only: the shipped Debug build can regenerate Arc proxies when an
output path is configured, and repository overrides can run other commands.

- **When it runs.** A harness that wires it as a turn-end hook runs it whenever
  the agent tries to end a turn; a failure blocks the turn and feeds the
  failure back. A turn end that continues an already blocked turn is not gated
  again, so after fixing, rerun the failed check yourself. Use the explicit
  `cratis_quality_gate` tool at a verification checkpoint if your harness
  provides it, or run the script directly if neither mechanism is available.
- **What it sees.** Tracked files that differ from `HEAD` plus untracked,
  non-ignored files. Committed work is invisible: after a commit the runner
  finds nothing and stays silent, so it is not a pre-push gate. The shipped
  gates ignore changes under `.cratis/`, `.pi/` and `.claude/`, and in the agent scratch folder.
- **Which gates run.** A gate runs when a changed file matches its `changed`
  globs and not its `excludeChanged` globs, every `requires` entry holds, and
  its project is found. Otherwise it is skipped (no matching change) or a
  NO-OP with a message.
- **Where it runs.** A root solution or workspace gets one repository-wide run.
  Otherwise the gate runs once per affected project directory, choosing the
  deepest containing project. Ambiguous ownership, a mix of runnable and
  unrunnable directories, or a directory outside the repository reports
  UNVERIFIED. If there is just one eligible project, it also owns changed files
  outside its directory.
- **Outcomes.** Exit 0 means no failure was reported, not that anything ran.
  Confirm the intended commands ran and produced evidence. A clean tree,
  skipped gate, empty plan or dry run verifies nothing. A command failure,
  timeout or rejected plan exits 2. On command failure, read the gate name,
  command, working directory, log tail and full log path; a timeout also
  prints a narrower command. Normally the runner stops at the first failure.
- **Missing jq.** On a dirty tree, the runner normally blocks and asks for jq.
  Dry run can print that prerequisite error and still exit 0 without a plan.

The runner covers the current working-tree changes, not the whole CI matrix.
Fix what this change caused and report a failure that predates it as unrelated;
never change code merely to make a gate pass, and never suppress warnings.

## Default path

Names such as `OWNER/REPO`, `ci.yml` and `Source/App` are illustrative.

1. **Derive the local gate.** Read `.github/workflows/`, following reusable
   workflows and invoked scripts. Extract commands, solution and test
   selection, configuration, warning settings, analyzers, lint and formatting
   checks. Honor explicit local gates in the repository. Otherwise size the
   gate by rule `criticality-tiers`: Tier A runs full local gates for changed
   inputs and dependencies, Tier B runs the named smoke check, and Tier C adds
   no mandatory specs or full local gate. At every tier keep applicable checks
   for security, authorization, redaction, integrity and migrations, event
   schema compatibility, upcasting, replay, projection idempotency, published
   contracts and runner cost. Keep required product coverage unless a
   validated narrower replacement exists.
2. **Iterate narrowly.** While coding and writing specs, run the smallest
   owning check that could disprove the change (affected projects, one spec
   project). Do not repeat a passing check on unchanged inputs.
3. **Run the final gate once** on the final state: execute every selected CI
   shard in full, retaining CI's selection but removing extra iteration-only
   filters. Match configuration, properties and warning settings, one bounded
   phase at a time. For a dependency or analyzer bump, run the exact CI Release
   build; a Debug build is not evidence. Capture each producer's exit status;
   filtered output is not evidence. See Phase execution in
   [gate operation](references/gate-operation.md).
4. **Name the gaps.** Leave wider matrix and integration coverage to required
   CI when CI runs it on the candidate. If CI lacks it, run a compensating
   check where possible and report what remains unverified.
5. **After an authorized push, capture the triggering run.** Record the full
   candidate SHA and identify the run ID for each required workflow, using the
   trigger record to distinguish repeat events and dispatches for the same SHA.
   If the run is missing or ambiguous, do not loop or guess. See Exact-run
   verification in [gate operation](references/gate-operation.md).
6. **Hold one bounded blocking watch per run.** Announce the run ID and head;
   do independent work or let a harness background job hold the same watch.
   Do not poll manually. After completion, check the captured run and attempt,
   every expected job and shard, and actual execution evidence. If watching PR
   checks instead, recheck the PR head after the watch. If the watch cannot
   finish in the session, leave a `cratis-session-handoff` with the SHA, run ID
   and outstanding checks; report the wait as incomplete. A watch timeout does
   not cancel the run and is not a test diagnosis.
7. **On failure, diagnose once and fix together.** Read the failed logs once,
   account for every failed job, fix all in-scope causes, rerun the local gate
   and push once. See Diagnose once, fix together in
   [gate operation](references/gate-operation.md).
8. **Report** the exact commands and exit results: local results, CI results
   and omissions, each separately. Put verification notes in reviewer
   comments, not in the release-note description.

## Capability catalog

See the named sections in [gate operation](references/gate-operation.md).

### Deriving and running local gates

- **Result reuse:** reuse a pass only on unchanged inputs and configuration; rerun after a fix.
- **Assembled candidate:** the assembler runs the final gate on the combined state; each delivery brings targeted results.
- **Affected tests:** `cratis affected run --level project` narrows iteration or PR checks on a matching clean commit with supported xUnit executable tests. Use explicit checks on dirty inputs or unsupported tests. See Phase execution and `cratis-ci-pipeline-performance` for options.
- **Phase budgets:** about 120 seconds for a targeted check and 300 for a build or test phase. Explain any longer budget first. Above 600 seconds, proceed if the user requested the suite; otherwise ask. See Phase execution.
- **Machine sharing:** cap parallelism and run one heavy phase at a time. See Local first, and resource-aware.
- **Generated code:** a command, read model or query shape change runs the repository's proxy and API regeneration checks. Never hand-edit generated files. A package bump regenerates the checked-in snapshots that pin versions, in the same commit.
- **Arc proxies:** where generation is configured, run local regeneration and review the generated diff before final verification (`cratis-arc-generate-proxies`); CI verifies committed proxies. Mirror the target workflow's proxy flags and analyzer layout; see Phase execution.
- **Spec-project coverage:** report an unexecuted project as unverified; in an authorized CI coverage audit, require an executable coverage gate and add it if missing. See Spec-project coverage audit.
- **Build-affecting path contract:** when editing triggers, check that required inputs still reach build and tests. The workflow's own path filter can prevent the run that would expose a hole. See Build-affecting paths.
- **Chronicle hot-core gate:** when ordinary specs pass but hot-core stays red, use `cratis-platform-contribute-change` to diagnose or request integration for the same head; a green run for another head does not count.
- **Integration and containers:** run local integration only when the tier policy or a bounded cross-repository proof calls for it, with deadlines and owned-resource cleanup. See Integration and containers.
- **Hung test run:** capture a mini hang dump, read the stacks, and delete the dump. See Integration and containers.

### Quality-gate runner configuration

- **Shipped defaults:** `.cratis/ai/hooks/scripts/quality-gates.json`. This file is managed; never edit it, because the next update reports drift or discards the edit.
- **Project overrides:** `.cratis/ai/quality-gates.project.json` shallow-merges by gate `id`; specified gate or top-level fields replace inherited values. A new `command` with no `requires` drops inherited `requires.packageScripts`. Unknown IDs are reported and ignored; invalid JSON leaves defaults unchanged.
- **Explicit tool:** `cratis_quality_gate` runs in the foreground with a deadline and cancellation. After regeneration or another edit, review changes and rerun on stable inputs. Its tracked-file check is Git-visible, not byte-exact: clean filters, EOL normalization, `assume-unchanged` and `skip-worktree` can hide raw changes. Verify raw content separately when needed.
- **Direct run:** use the repo-root invocation in Direct invocation under your own whole-run deadline if no hook or tool is available; confirm execution, not just exit 0.
- **`CLAUDE_PROJECT_DIR`:** set to the target worktree root for direct invocation when the inherited environment might point at another project.
- **`CRATIS_HOOKS_GATES=<path>`:** replaces the default file with another configuration, for example to add gates for a toolchain the defaults do not cover. Project overrides still merge over it. A missing or invalid file runs no gate and exits 0 with a message; that is not a pass.
- **`failFast`:** stop at the first failed gate (default). Set it to `false` to run every selected gate and report all failures; the run still exits 2.
- **`maxOutputLines`:** how many trailing log lines a failure prints (default 60).
- **Dry run:** `CRATIS_HOOKS_GATE_DRYRUN=1` prints the dispatch plan (`RUN`, `SKIP`, `NO-OP`) without running commands. Use it with Direct run to confirm an override; rejected discovery, partial readiness or an invalid selected timeout can exit 2. No checks run; the explicit tool reports not verified without executing a plan when this is set.
- **Skipping the gate:** `CRATIS_HOOKS_SKIP_GATE=1` in the runner environment skips verification; an agent never sets it. Only a person may set it in the harness startup environment to skip a harness-owned gate.
- **`enabled`:** do not use `enabled: false` to disable the runner; its fallback treats `false` as unset.
- **`gates`:** ordered gate objects; replace the configuration to add a new ID, or override existing IDs in the project file.
- **Explicit-tool deadline:** the tool's `timeoutSeconds` argument, else `CRATIS_HOOKS_GATE_TIMEOUT_SECONDS`; 300 seconds by default, clamped to 1–600, covering planning and every gate. Raise it only for a concrete reason within the approved budget. A timeout or cancellation is not verified.
- **Scripts directory:** gate commands see `CRATIS_HOOKS_SCRIPTS_DIR`, the shipped scripts directory, so a custom gate can call a shipped script.

Gate fields:

- `id`: stable identifier, shown in failures, used to match overrides.
- `description`: one line, shown in the plan.
- `changed`: repository-relative globs; at least one changed file must match.
- `excludeChanged`: globs that never count as a relevant change. An override replaces the whole list, so restate every shipped entry you still need (build output, `node_modules`, the `.cratis/**`, `.pi/**` and `.claude/**` trees, and the agent scratch folder). Drop the tree entries only when the repository's own source lives there.
- `requires.commands`: executables that must be on `PATH`.
- `requires.paths`: literal repository-relative paths that must all exist.
- `requires.packageScripts`: `package.json` scripts that must exist in the working directory. A `g:` script may live in the root `package.json` (Yarn workspaces).
- `workingDirectory`: fixed repository-relative directory; wins over discovery. With neither directory field set, the gate runs at the root.
- `workingDirectoryFrom`: project-file globs; the command runs in the owning project's directory, and the first glob with an eligible project wins. Discovery uses Git-visible paths and excludes the installed corpus and symlinks resolving outside the repository.
- `command`: argument array, executed directly without a shell and with no input; a command that needs a shell runs `bash -c` explicitly.
- `timeoutSeconds`: per-directory deadline, a whole number from 1 to 86400; any other value reports UNVERIFIED. A timeout is not verified.
- `timeoutHint`: the narrower command to print on timeout; never executed.

Shipped gates, in order. The backend gates trigger on `.cs`, project and solution files (the builds also on `.props` and `.targets`), need `dotnet`, and run in the directory of the discovered `.slnx` or `.sln`, root first. The frontend gates trigger on `.ts` and `.tsx` files, need `yarn`, and run in the discovered `package.json` directory, root first. Apart from `.play` files, which select `screenplay-validate`, no other change, such as a `package.json`, stylesheet or workflow edit, selects a shipped gate.

- `backend-build-debug`: Debug build; regenerates Arc proxies where the project sets a proxy output path.
- `backend-specs`: runs built Debug specs for each target framework of the selected solution (120-second deadline). Built executables run directly; only supported legacy VSTest projects use `dotnet test`. Needs Node.js. A selected suite with no passing specs or unverifiable counts fails, as does an unsupported runner or custom entry point; a solution with no test projects is a no-op. Use a repository-owned `command` for unsupported runners.
- `backend-build-release`: Release build with `CratisProxiesSkip=true` and `CratisProxiesOutputPath` cleared; build only, not Release spec execution.
- `frontend-lint`: `yarn lint:ci`, when that script exists.
- `frontend-compile`: `yarn g:compile`, when that script exists.
- `frontend-compile-specs`: `yarn g:compile:specs`, when that script exists.
- `frontend-specs`: `yarn test`, when that script exists.
- `screenplay-validate`: triggers on `.play` files, needs `cratis`, and runs `cratis-validate-play.sh` from the repository root to validate each affected Screenplay model.

Built-spec runner (`cratis-run-specs.sh`) options, for overrides that run already built suites:

- `--no-build`: required; restore and build first with the matching configuration and frameworks.
- `--project <path>`: select one project directly instead of discovering a solution.
- `--solution <path>`: select a solution when the working directory does not contain exactly one; mutually exclusive with `--project`.
- `--configuration <name>`: choose the configuration of the built output when it is not Debug.
- `--framework <name>`: run one framework instead of all declared frameworks; every selected test project must declare it, so select a single project if frameworks differ.

### Watching and acting on CI runs

- **Find the run:** `gh run list` narrows by workflow, commit and event; correlate the run ID with the triggering action, not just those filters. See Exact-run verification.
- **Blocking watch:** `gh run watch <id> --exit-status` waits for the run conclusion. `--interval <seconds>` reduces API traffic on long runs; `--compact` shows only relevant and failed steps.
- **Pull request alternative:** if the token cannot use `gh run watch` (for example, a fine-grained PAT), `gh pr checks <pr> --watch --required` follows the moving head; check the SHA before and after, and reconcile exact-head results separately. `--fail-fast` is for stopping on the first failure, not proving full completion.
- **Failed logs:** `gh run view <id> --log-failed`, read once after the run completes.
- **Every job:** `gh run view <id> --json jobs` inspects jobs and steps for the run; compare against expected coverage even on green.
- **Rerun a confirmed flake:** `gh run rerun <id> --failed`, once, after the run completes. `--job <databaseId>` reruns one job; take the ID from `--json jobs`, because the job number in the browser URL is rejected. A rerun keeps the run ID, so watch the same ID again. See Diagnose once, fix together.
- **Inspect before cancelling:** `gh run view <id> --json workflowName,event,headBranch,headSha,status,createdAt`.
- **Cancel:** `gh run cancel <id>`, only for the session's own superseded or folded run. Never use it on release, publish or deploy runs. See Cancel only owned, superseded work.
- **Non-fast-forward push:** merge the remote branch, rerun the strictest checks, push normally, and never force-push. See Writeback after a non-fast-forward push.

## What breaks

- A local build presented as integration proof hides coverage deferred to CI.
- Treating a silent quality gate as a pass when it saw no change, only
  committed work, or only files no gate watches.
- Ending the turn after a blocked gate without rerunning the failed check
  leaves the fix unverified.
- Watching the newest run can select the wrong head or another dispatch of the same head.
- A green watch can hide skipped jobs, missing shards or an empty test selection.
- Manual polling duplicates the watch and wastes time without improving proof.
- Blind retries and one push per failure spend checks without fixing the run.
- Broad container cleanup destroys resources the phase does not own.

## How it is proven

The intended local checks ran and passed on the final state. For CI, the
identified run and attempt cover the exact head, every expected job passed
or is demonstrably not applicable, and results prove each required test
shard executed, including integration deferred to CI. A watch exit alone,
timeout, cancellation, UNVERIFIED gate, missing check or unobserved result
cannot establish a pass.
