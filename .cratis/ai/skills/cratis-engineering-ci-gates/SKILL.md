---
name: cratis-engineering-ci-gates
description: Use when matching local checks to CI or waiting for an exact workflow run. Not for assembling a release candidate (use cratis-engineering-release-trains).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-engineering-ci-gates/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Run the gate once, then watch the exact run

Operate checks; do not redesign workflows here. Run the applicable local gates
before pushing and require the repository's required CI checks before merging.
For release labels and PR body checks, use
`cratis-platform-prepare-release-pr`.
A `no-release` label never waives required checks.
A request to verify does not authorize a push.

## Derive the local gate

Hook gate configuration: shipped defaults `.cratis/ai/hooks/scripts/quality-gates.json`;
project overrides `.cratis/ai/quality-gates.project.json` shallow-merge by gate id
(command without requires drops inherited packageScripts). `CRATIS_HOOKS_GATES`
replaces defaults; project overrides still apply.

1. Read `.github/workflows/` and the repository's tier policy. Follow reusable
   workflows and invoked scripts. Extract commands, solution and test selection,
   configuration, warning settings, analyzers, lint and formatting checks.
2. Honor explicit local gates. Otherwise choose the smallest owning check that
   could disprove the changed promise. For Tier A (criticality-tiers), run the
   full local gates for the changed inputs and their dependencies. Use CI's
   configuration and warning settings; for a dependency or analyzer bump, the
   exact CI Release build is the gate, and a Debug build is not evidence. Reuse
   passing results only for the same inputs and configuration.
3. Leave wider matrix and integration coverage to required CI where it runs on
   the candidate. If CI is absent or skips the changed contract, name the gap,
   run a compensating check where possible and report what remains unverified.
   A spec project that no CI test job executes is unverified: report it. Audit
   or add project coverage gates only on an authorized CI-coverage task.
4. A change to a command, read model or query shape runs the repository's proxy
   and API regeneration checks; never hand-edit generated files. A package bump
   regenerates the checked-in snapshots that pin versions, in the same commit.
   For Arc TypeScript proxy generation in the client's Debug build, use
   `cratis-arc-generate-proxies` (`cratis/arc/core`). Keep generation out of CI and
   its local mirror. Mirror the workflow’s configured suppression; when adding
   it to an Arc build, pass `-p:CratisProxiesSkip=true`.

Before pushing, run every required local gate not yet passed on the candidate.
When several deliveries form one candidate, the assembler runs the final gate
on the assembled state; deliveries bring targeted results. A changed state after
a failure needs the required gate again.

Read [local phase execution](references/gate-operation.md#phase-execution) when
setting deadlines, parallelism, or capturing check evidence.

## Watch the exact run

After an authorized push, capture the full head SHA and discover the run for the
intended workflow. For example:

```bash
head_sha=$(git rev-parse HEAD)
gh run list --repo OWNER/REPO --workflow ci.yml --commit "$head_sha" \
  --json databaseId,headSha,event,status
```

Select the exact run ID, not the newest run by time or branch alone. Disambiguate
multiple events or dispatches for the same SHA. Capture one ID per required
workflow. If no matching run is visible, report that no run was captured; do not
start a status-query loop or guess an ID.

Start one blocking watch for that run, with a deadline sized to the repository:

```bash
gh run watch <id> --repo OWNER/REPO --exit-status
```

A background job, if the harness has one, can hold the same blocking watch.
Never re-query status by hand. Use the watch's completion and exit status, not
repeated `gh run list`, `gh run view` or PR-check requests while waiting.

Say: "Waiting on CI run <id> for the current PR head." Do independent work while
it runs. If none remains, end the turn. If the watch cannot finish in the session,
leave a `cratis-session-handoff` with the SHA, run ID and outstanding checks;
report the wait as incomplete, not successful. A watch timeout does not cancel
the remote run and is not a failed-test diagnosis.

Read [failure diagnosis and cancellation](references/gate-operation.md#diagnose-once-fix-together)
for failed or superseded runs, and [container checks](references/gate-operation.md#integration-and-containers)
before running local integration.

## What breaks

- A local build presented as integration proof hides coverage deferred to CI.
- Watching a branch's newest run can report success for the wrong SHA.
- Manual polling duplicates the watch and wastes time without improving proof.
- Blind retries and one push per failure spend checks without fixing the run.
- Broad container cleanup destroys resources the phase does not own.

## How it is proven

The derived local commands exit successfully on the final state. The blocking
watch for each required run exits successfully for the exact head SHA, including
integration coverage deferred to CI. A timeout, cancellation, missing check or
unobserved result stays unverified. Report local results, CI results and omissions
separately; no inventory or receipt substitutes for running the checks.
