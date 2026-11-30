<!-- cratis-ai-managed: skills/cratis-engineering-ci-gates/references/gate-operation.md -->
# Running and diagnosing gates

## Contents

- Phase execution
- Local first, and resource-aware
- Diagnose once, fix together
- Cancel only owned, superseded work
- Integration and containers

## Phase execution

- Budget targeted checks around 120 seconds and build/test phases around 300 seconds;
  explain any longer budget first, and obtain explicit approval before a phase exceeds
  600 seconds. Do not blindly retry or repeat passing tests on unchanged inputs without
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
- Fast feedback is a product requirement: a spec takes milliseconds, the suite seconds;
  specs share setup and run in parallel; analyzers must not halt builds. CI builds the
  spec path without analyzers and enforces them, warnings as errors, in a parallel
  required job; the pre-push gate runs them. A slowdown is a defect.

Report the exact command and result. Put verification and deferred coverage in
reviewer comments, not the release-note description.

## Local first, and resource-aware

CI is the final confirmation before merge and deploy, never a feedback loop.
Pass the applicable local gates before an authorized push. Do not push to see whether something compiles or passes, and do not use
a red run to discover the next failure.

Several agents, worktrees or builds often share one machine. Keep it responsive:

- Cap parallelism, for example `dotnet build -m:2`, built spec executables with their
  runner-specific thread limit, and `vitest run --maxWorkers=2`. Do not pass MSBuild
  `-m` to executables; `dotnet test <project> --no-build -m:2` uses the MSBuild-backed VSTest
  command; use the native runner options for Microsoft.Testing.Platform.
- Run one heavy phase at a time (build, then specs, then frontend lint and
  tests), never several at once.
- If another session is using the same machine for a heavy phase, wait or lower
  parallelism; do not retry a starved or timed-out phase at full parallelism.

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

When a test run hangs, ask for a mini hang dump (`--blame-hang-dump-type mini` on VSTest, `--hangdump-type Mini` on Microsoft.Testing.Platform). Read the stack (for example `dotnet-dump analyze <file>` then `clrstack -all`), keep the text output, and delete the `.dmp` file. Use a full dump only for a named investigation that needs heap contents.

For a repository's Compose test setup, one scoped teardown example is
`docker compose -p <task-project> down`, under its own deadline. Do not add
volume deletion unless those volumes are disposable and owned by this task.
Keep secrets out of logs and artifacts.
