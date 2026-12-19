<!-- cratis-ai-managed: skills/cratis-engineering-ci-gates/references/gate-operation.md -->
# Running and diagnosing gates

## Contents

- Phase execution
- Direct invocation
- Local first, and resource-aware
- Exact-run verification
- Diagnose once, fix together
- Cancel only owned, superseded work
- Writeback after a non-fast-forward push
- Integration and containers
- Spec-project coverage audit
- Build-affecting paths

## Phase execution

- Budget targeted checks around 120 seconds and build/test phases around 300 seconds;
  explain any longer budget first. Above 600 seconds, proceed if the user requested
  the suite; otherwise ask. Do not blindly retry or repeat passing tests on unchanged inputs without
  a flaky-test hypothesis or required matrix.
- Separate status/fetch from builds, Debug from Release, each test project, and frontend
  lint/compile/test/build. Do not combine these into an opaque command with a large
  outer timeout. Expose progress and cancellation; report the precise failed or
  timed-out phase and do not continue dependent phases after failure.
- Capture the producer's exit status before summarizing output; `pipefail` alone is
  insufficient with early-closing consumers such as `head`. Never use
  `build/test | grep | sort/head/tail` as gate evidence. Printed zero-error counts are
  not proof of success. Preserve needed full diagnostics in the task’s ignored scratch folder
  logs rather than hiding them in `/tmp`.
- Treat analyzer builds as separate evidence when CI does. Arc clears
  `CratisProxiesOutputPath` and splits the analyzer-disabled Release spec build
  from its scoped, sharded analyzer jobs. Chronicle uses `DisableProxyGenerator`
  and pairs its analyzer-disabled Release spec build with separate analyzer
  builds, including the DEVELOPMENT lane when selected. The CLI's Release spec
  build does not disable analyzers. Copy the target workflow's properties,
  scope, framework and warning settings; don't borrow flags or skip analysis
  just because another workflow does. Don't reuse analyzer-disabled outputs
  where an incremental build could skip analysis. Keep feedback fast: share
  setup and parallelize specs safely rather than weakening coverage.
- Use `cratis affected run --level project` only with a matching clean target
  commit and supported xUnit spec executables. It selects from a Git commit
  diff but builds in the checkout: uncommitted edits can change the build
  without affecting selection. For dirty work, explicitly run the owning test
  projects and dependents. If the runner or selection cannot prove coverage,
  use the repository's runner and widen the check.

Report the exact command and result. Put verification and deferred coverage in
reviewer comments, not the release-note description.

## Direct invocation

When neither a harness hook nor the explicit tool is available, run this under
an external phase deadline from inside the target worktree:

```bash
(
  root=$(git rev-parse --show-toplevel) && cd "$root" &&
    CLAUDE_PROJECT_DIR="$PWD" bash .cratis/ai/hooks/scripts/cratis-quality-gate.sh </dev/null
)
```

Set `CRATIS_HOOKS_GATE_DRYRUN=1` for the invocation to inspect selection. A
rejected plan is not an empty successful plan. Successful commands write their
output to gate logs, not necessarily the terminal; with empty stdin the usual
log directory is `${TMPDIR:-/tmp}/cratis-hooks/nosession/gate-logs`. Check fresh
logs against the intended plan, including test counts. A missing, stale or
no-op log cannot establish that a command ran and verified anything.

If automatic discovery cannot identify the frontend lint owner, set only the
directory in `.cratis/ai/quality-gates.project.json`:

```json
{ "gates": [ { "id": "frontend-lint", "workingDirectory": "Source/App" } ] }
```

## Local first, and resource-aware

CI is the final confirmation before merge and deploy, never a feedback loop.
Pass the applicable local gates before an authorized push. Do not push to see whether something compiles or passes, and do not use
a red run to discover the next failure.

Several agents, worktrees or builds often share one machine. Keep it responsive:

- Cap parallelism, for example `dotnet build -m:2` and `vitest run --maxWorkers=2`.
  A built spec executable takes its own runner's thread limit; MSBuild's `-m` means
  nothing to it. Under VSTest, `dotnet test <solution> --no-build -m:2` limits how many
  test projects run at once; under Microsoft.Testing.Platform use that runner's own
  options instead.
- Run one heavy phase at a time (build, then specs, then frontend lint and
  tests), never several at once.
- If another session is using the same machine for a heavy phase, wait or lower
  parallelism; do not retry a starved or timed-out phase at full parallelism.
- Treat a cold full spec run of about a minute as a budget to protect; never
  meet it by deleting coverage.
- Add an analyzer or source generator only if it stays cheap on every build;
  report a slow one to its owner instead of working around it.

The pull-request policy check (`policy / verify`) is a required gate like any
other. Run its local checker before submitting a description or changing a
label; see `cratis-commits-and-pull-requests`.

## Exact-run verification

1. Capture the candidate SHA and the triggering event, including the PR or ref.
   For an authorized manual dispatch, record the run URL/ID returned by the
   dispatcher when available. Otherwise capture the dispatch time, actor and
   existing matching run IDs before triggering; correlate the new ID with
   the recorded dispatch, including its inputs or a unique run title if the
   workflow exposes them. Repeat dispatches can share SHA, workflow and event.
   If two candidates remain indistinguishable, report uncertainty; don't
   assume the newest one is yours.
2. When looking up the run, use the repository explicitly and narrow by the
   recorded workflow and commit. Include event, branch, creation time and
   title in the result so you can reconcile the trigger:

   ```bash
   gh run list --repo "$repo" --workflow "$workflow" --commit "$head_sha" \
     --json databaseId,attempt,headSha,event,headBranch,createdAt,displayTitle,url
   ```

   For a PR workflow that tests a generated merge commit, verify its association
   with the captured PR head; do not assume the checkout SHA is the PR head.
3. Watch the identified run with `gh run watch "$run_id" --repo "$repo"
   --exit-status` under a deadline. When watching PR checks instead, capture
   `headRefOid` via `gh pr view "$pr" --repo "$repo" --json headRefOid` before
   and after the watch. If the head moved, the watch is not evidence for the
   new head; bind a new verification to it if authorized. Even if the head is
   unchanged, reconcile the required checks with the exact run(s) and SHA.
4. After completion, inspect `gh run view "$run_id" --repo "$repo" --json
   attempt,headSha,status,conclusion,jobs` for that run. Confirm the intended
   attempt (reruns reuse the ID); for an earlier attempt, select it with
   `--attempt` when viewing results. Compare the jobs and steps against the
   workflow conditions and matrix expected for this change. A required job or
   shard that did not run is not a pass; accept a skip only when the workflow
   and gate policy show the coverage is not applicable. Confirm nonzero
   execution of each required test selection using that run's reports, logs
   or an execution assertion that checks those results. A green conclusion
   alone can hide a skipped job, missing shard or an empty selection.

## Diagnose once, fix together

After the run completes with a failure:

1. Read the failed logs once, for example
   `gh run view <id> --repo OWNER/REPO --log-failed`.
2. Check other jobs in that completed run, for example
   `gh run view <id> --repo OWNER/REPO --json jobs`. Account for every failure,
   including independent failures beyond the first red job.
3. Fix all in-scope causes together. Report unrelated or unavailable causes as
   blockers rather than silently waiving them. Re-run the required local gate
   on the fixed state, then push once when the request authorizes it.
4. Flaky tests never hang a release. Classify within about 15 minutes from one
   failed-log read and the test's history on main: real (in code the change
   touched) or flaky. A flaky or pre-existing claim needs independent root-cause
   validation; an unknown or repeating failure without a matching signature is
   real and a blocker, not a quarantine candidate.
   - Confirmed flake: after the run completes, rerun once, e.g.
     `gh run rerun <id> --repo OWNER/REPO --failed`; a known flake with a
     matching signature may go straight to quarantine. If it fails again,
     quarantine the test in the same train via the repo's mechanism, open a
     tracked "Flaky: <test>" issue with the evidence (label `flaky`), and push
     once. Never quarantine silently or disable security or critical-path
     coverage; if the security lens vetoes, evict the item or escalate.
   - Real failure: fix in one round or evict the item. Never retry in loops; a
     train waits at most one CI cycle on a flake.

Never put a CI skip token in a title or commit. Do not spend a push on each
individual fix or use CI to discover whether speculative fixes compile.

## Cancel only owned, superseded work

Cancellation needs a reason and an exact target. Within an authorized shipping
or folding request, cancel only runs started by the session's own superseded or
folded pushes. Anyone else's run needs the owner's agreement. Merely sharing a
branch or finding a duplicate run does not establish ownership.

Before acting, inspect each candidate, for example:

```bash
gh run view <id> --repo OWNER/REPO \
  --json workflowName,event,headBranch,headSha,status,createdAt
```

Confirm the initiating push, workflow and SHA against the superseding head or
folded PR. Inspect the workflow's jobs if its effects are unclear. Never cancel
a release, publish or deploy run, regardless of ownership or workflow name.
Do not cancel a check whose result a queued or running publication needs, or a
required check about to gate a merge. Another owner's watched merge run needs
that owner's agreement. Even with agreement, release, publish and deploy runs
and checks needed by publication remain protected.

Re-read immediately before cancelling so drift cannot widen the target. Do not
cancel by branch, name or age alone, or use a bulk cancellation command. Once
confirmed, for example:

```bash
gh run cancel <id> --repo OWNER/REPO
```

Report one line naming the run ID and superseding or folding reason. If ownership
or downstream use is uncertain, leave it running and report the uncertainty.

## Writeback after a non-fast-forward push

When a push is rejected as non-fast-forward, fetch and merge the remote tracking branch (or `git pull --no-rebase` with the intended upstream; a plain `git pull` is unsafe when `pull.rebase` is set). Stop on conflict. Rerun the strictest checks, including Release analysis: a bot's Debug build can pass while a consumer's Release analyzers fail. Then retry the normal push. Never force-push.

## Integration and containers

Run local integration only when the tier policy calls for it or a bounded
cross-repository proof needs it. Give every container phase and Docker call a
deadline, including startup, image builds, tests and teardown. A background job
is not a timeout or a cleanup policy.

Keep track of the containers and networks created by the phase. On success,
failure, timeout or abandonment, stop and remove only those owned resources.
Use exact IDs or a task-specific Compose project; confirm ownership before
removal. Do not restart a shared daemon or stop another task's services.
Never run `docker system prune -a` or `docker image prune -a`.

When a test run hangs, ask for a mini hang dump: `--blame-hang-dump-type mini` on VSTest (`--blame-hang-timeout <timespan>` sets the per-test limit), or `--hangdump --hangdump-type Mini` on Microsoft.Testing.Platform with the hang-dump extension (`--hangdump-timeout <timespan>` sets the limit; the type flag alone is rejected). Read the stacks (for example `dotnet-dump analyze <file>` then `clrstack -all`), keep the text output, and delete the `.dmp` file. Use a full dump only for a named investigation that needs heap contents.

For a repository's Compose test setup, one scoped teardown example is
`docker compose -p <task-project> down`, under its own deadline. Do not add
volume deletion unless those volumes are disposable and owned by this task.
Keep secrets out of logs and artifacts.

## Spec-project coverage audit

Only on a task that asks to audit or add CI coverage. Otherwise report an
unexecuted spec project as unverified and move on.

1. Discover every spec project independently of CI's test selection.
2. Map each project to the CI job, command and filter that runs it. Follow
   reusable workflows and scripts, expand matrices, and evaluate job and step
   conditions for the relevant event. A build-only job, solution membership, a
   skipped conditional job or a filter that excludes all of a project's specs
   does not cover it.
3. Prove execution for the head SHA: per-project results from the executed
   jobs, with a nonzero count of executed specs. A static mapping alone does
   not prove the tests ran.
4. Fail closed on empty or unknown discovery, unresolved selection or
   conditions, missing results or uncovered projects. Print each omitted
   project with the missing or excluding job, command or filter.

Use the repository's own executable coverage gate. If none exists, add one as
part of the authorized audit and wire it into CI to fail when a discovered
project lacks execution evidence. Self-test it with a project omitted from
execution and one whose filter selects nothing. Every spec project must run
in some CI test job or be removed.

## Build-affecting paths

When changing CI triggers or build inputs, keep a committed path contract of
inputs that must trigger build and tests, including non-code inputs such as
central dependency, SDK and analyzer configuration. A hole in a workflow's
own path filter is silent: a change confined to the omitted path never starts
that workflow, so its in-workflow check cannot catch that event.

Chronicle checks its committed build-affecting paths against the build PR
trigger, and the subset used by generated client snippets against the snippet
PR trigger. Use `paths`, not `paths-ignore`: the checker rejects the latter,
nonexistent entries, and contract files or subtrees with uncovered paths. It
also probes `!` exclusions for holes inside a subtree. The workflow runs the
checker and its self-tests before compilation. Run the check independently
when changing triggers or inputs, and keep edits to the contract, checker
and workflow definitions covered by the build trigger. When narrowing the
contract, say in the PR exactly what stops being checked.
