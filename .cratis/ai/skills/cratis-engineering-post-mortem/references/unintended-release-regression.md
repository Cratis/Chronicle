<!-- cratis-ai-managed: skills/cratis-engineering-post-mortem/references/unintended-release-regression.md -->
# Example: an unrelated release shipped a regression to production

## Contents

- Summary
- Status and scope
- Impact
- Timeline (UTC)
- Evidence
- Verified facts
- Unverified claims
- Detection
- Root causes
- What went well
- What went poorly
- Where we were lucky
- Actions
- Lessons
- Redaction note

**What this example shows.** A regression introduced in a dependency reached
production by an accident of how the deploy works, then stayed hidden behind
checks that could not see it. It shows a UTC timeline with `Verified`,
`Inferred` and `Unverified` rows, deployment timings distinct from outage
duration, shared root causes, a numbered list of detection gaps, actions with
one outcome, one owner and one linked issue each, and lasting gates that state
what they address, what they cost and when to retire them. Names are illustrative.

---

# Post-mortem: Live data broken after an edge proxy upgrade

Blameless. Status: **Draft**. Times UTC; `<date>` is the day of the outage and
`<date-n>` is n days earlier. A time marked approximate is never Verified.
Every claim carries a confidence: Verified, Inferred or Unverified. Tracker
status as read at write time. Evidence was gathered read-only from pipeline
runs, change requests and issues; no cluster access, so pod facts come from
cited run data.

## Summary
An edge proxy change made live queries and commands return 404 under a
reserved prefix (fix change request). The proxy reached production at
10:08Z because an unrelated release deployed the moving main branch instead
of the release commit (pipeline run). Smoke stayed green because it accepted
404 and the deep check bypassed the proxy (smoke script and run). A maintainer
recorded the failure at 15:33Z and released a fix at 15:39Z (fix change request).
The rollout completed at 18:21Z, and an anonymous check then returned 401
instead of 404 (rollout record and check result).

## Status and scope
Window: regressing rollout on `<date>` at 10:08:12Z; outage end unverified.
Declared by: not recorded; the earliest diagnosis is the maintainer's fix
change request. Review date: `<review-date>`. Severity: high (a core feature
unavailable to signed-in users). Systems: the edge proxy, the application
deploy pipeline and the smoke checks.

## Impact
The maintainer observed signed-in live data fail (fix change request).
Deployment timings are below; total outage duration is unknown. The rollout
record shows ready replicas and the anonymous check shows a 401 response.
Neither shows that a signed-in query received live data through the public
proxy, so recovery on that path remains unverified.

**Affected**
- Signed-in users relying on live data (Confidence: Verified, from the fix
  change request); the number affected is Unverified
- Plain HTTP commands and queries, which also returned 404 (Confidence:
  Verified, per the fix change request)
- Two other products appear unaffected (Confidence: Inferred, from deploy
  configuration that does not select the regressing proxy; runtime not checked)
- Users of the public image outside the organization (Confidence: Unverified)

## Timeline (UTC)
| Time (UTC) | Event | Source | Confidence |
|---|---|---|---|
| <date-3> 19:48Z | Proxy change opened by an automated agent identity, no linked issue | Change request | Verified |
| <date-3> 19:54:52Z | Merged with 0 reviews; released. The release note does not disclose the routing refusal | Change request, release | Verified |
| <date-1> (approximate; time of day unknown) | A targeted upgrade review of the proxy exists and missed the routing regression | Review notes | Unverified (review time not recorded) |
| <date> 09:49:55Z | Application configuration selecting the regressing proxy merged with 0 reviews | Change request | Verified |
| <date> 10:08:12Z | The pipeline for an unrelated release checks out the main branch (not the release commit) and updates both proxy deployments | Pipeline run | Verified |
| <date> 10:29Z to 10:31Z | A later pipeline run updates only the application; smoke passes | Pipeline run | Verified |
| <date> 10:47Z to 11:08Z | A manual production deploy fails rollout verification; unrelated to the bug | Pipeline run | Inferred (from the failure being in rollout verification of a different deployment) |
| <date> morning (approximate) | Agents report production healthy; the health endpoint and TCP probes cannot see the path | Incident notes | Unverified (time not anchored) |
| **<date> 15:33Z** | **A maintainer records a 404 on a signed-in live query, the only directly evidenced failure time** | Fix change request | Verified |
| <date> 15:33Z | A first user report is mentioned; its author and time are not cited | Fix change request | Unverified |
| <date> 15:39:17Z | Fix merged; released at 15:39:31Z | Fix change request | Verified |
| <date> 15:46Z | Application configuration change opened; root-cause comment at 15:47Z | Change request | Verified |
| <date> 16:11Z | An event-schema acknowledgement is added; without it the pipeline stops at the schema guard | Change request comment | Verified |
| <date> about 16:20Z (approximate) | A manual rollback was reportedly blocked pending an override | Incident notes | Unverified (approximate time) |
| <date> about 16:25Z (approximate) | The application deployment is scaled to zero by an unknown actor; a comment says another operator changed replicas | Change request comment | Unverified |
| <date> 16:41Z | Change request comment reports one replica | Change request comment | Verified |
| <date> 17:32:32Z | Configuration change merged; pipeline starts 17:32:36Z, behind two queued runs | Change request | Verified |
| <date> 18:21:28Z | Fixed proxy rollout completes; application replicas report ready at 18:21:30Z | Rollout record | Verified |
| <date> 18:31:49Z | Anonymous public check: live paths now answer 401 instead of 404 | Check result | Verified |

Deployment timings: 5h31m19s from regressing rollout to fix release; 2h41m57s
from fix release to fixed rollout. Neither interval measures the outage.

## Evidence
- Pipeline runs for the unrelated release, the later application run and the
  manual deploy, with the workflow definition.
- The proxy change request, its release, the fix change request and the
  application configuration change requests, with their comments.
- The smoke script and run, proxy rollout record and anonymous check result.
- Incident notes kept by the people responding.

**Evidence gaps:** proxy access logs, the cluster audit log and user reports
were not read; the first failed request, replica history and user count are
unknown. No signed-in result after rollout is cited.

## Verified facts
- The pipeline deployed the main branch instead of the release commit
  (pipeline run and workflow definition).
- The smoke step accepts either 401 or 404 for anonymous requests under the
  reserved prefix (smoke script).
- The deep live-query check runs in-cluster against the application and
  bypasses the proxy (smoke script).

## Unverified claims
- The first failed user request was after the deploy (raised by a reviewer).
  Confidence: Unverified. Why unverified: no access log was read. How to
  verify: read proxy access logs for the window.
- Signed-in live queries recovered at rollout (raised by a reviewer).
  Confidence: Unverified. Why unverified: readiness and the anonymous check
  did not exercise signed-in behavior. How to verify: find the first successful
  signed-in result after rollout in retained telemetry; otherwise leave the
  historical end time unknown and verify current recovery separately.
- No data corruption occurred (raised by a maintainer). Confidence: Inferred,
  from the bug failing closed on live paths only. Why not verified: writes were
  not examined. How to verify: compare writes before and after.
- A scale-down caused an additional outage (raised by an engineer).
  Confidence: Unverified. Why unverified: the reported scale-down has no
  audited time or corroborating request failures. How to verify: compare an
  authorized read of replica history with request telemetry.

## Detection
Found by a human, hours after rollout; no alert, smoke or agent check fired.
Why it was not found sooner:
1. The smoke sign-in step accepts 401 or 404, so the bug's 404 passed.
2. The deep check runs in-cluster against the application, bypassing the
   proxy.
3. The health endpoint and root path never touch the reserved prefix; proxy
   probes are TCP-only.
4. No external synthetic probe and no alert on live data.
5. Smoke cannot roll anything back.
6. The proxy had no consumer test against a real application; its own specs
   encoded the bug.
7. The upgrade review read release notes, which omitted the change.

## Root causes
- **Trigger:** the application pipeline for an unrelated release deployed the
  main branch, not the release commit, picking up the regressing proxy.
- **Root cause 1:** **Primary** Production ran a bad proxy because an unrelated
  release deployed it, because the pipeline deploys a moving branch instead of
  an immutable release reference, so an unrelated release ships every merge
  made since.
- **Root cause 2:** **Primary** The bad change existed because a routing change
  to security-critical infrastructure was merged in minutes, because required
  review was not enforced on the repository.
- **Root cause 3:** It stayed live for hours because the checks accepted
  "something answered" and could not see the failing path, because smoke
  accepted 401 or 404 and the deep check bypassed the proxy.
- **Contributing factors:**
  - Release notes did not disclose the behavior change, so a notes-based review
    could not find it.
  - No rollback path independent of building the application.
  - Incident fixes queued behind normal runs in the shared pipeline.
- **Detection and response gaps:** see Detection; reports of "healthy" did not
  name what the check could not cover.

## What went well
- The maintainer diagnosed and shipped the fix within six minutes of opening;
  it uses an explicit owned-path list rather than a revert.
- Cause and affected paths are clearly written in the fix and rollout change.

## What went poorly
- The smoke check was shaped so the failure passed.
- An unreviewed merge to an authentication component, and a deploy that
  carried unreviewed main-branch content inside an unrelated release.
- Post-rollout checks did not establish signed-in recovery.

## Where we were lucky
- The bug failed closed (404), not as an authentication bypass.
- No data corruption is known (Inferred, from live paths only).
- A maintainer could diagnose from a signed-in browser.

## Actions
| # | Action | Type | Owner | Issue | Status |
|---|---|---|---|---|---|
| 1 | Forward service-owned paths in the proxy | fix | Proxy team | <owner/repo>#<n> | Done |
| 2 | Roll out the proxy routing fix | mitigate | Release team | <owner/repo>#<n> | Done |
| 3 | Deploy the release commit's configuration, never the main branch | prevent | Release team | <owner/repo>#<n> | Open |
| 4 | Record the deployed image digest for every deploy | mitigate | Release team | <owner/repo>#<n> | Open |
| 5 | Block proxy releases that fail a consumer route test; addresses: a routing regression reached production undetected; costs: one integration check per release; retire when: an equivalent release gate covers the same routes | prevent | Proxy team | <owner/repo>#<n> | In progress |
| 6 | Disclose routing and authentication behavior changes in proxy release notes; addresses: behavior omitted during review; costs: a documentation step for affected changes; retire when: equivalent consumer guidance is generated and checked | process | Proxy team | <owner/repo>#<n> | In progress |
| 7 | Assert the exact anonymous status in smoke | detect | Release team | <owner/repo>#<n> | In progress |
| 8 | Roll back automatically when smoke fails | mitigate | Release team | <owner/repo>#<n> | In progress |
| 9 | Add a signed-in smoke check from CI | detect | Release team | <owner/repo>#<n> | Open, blocked on a CI identity |
| 10 | Verify signed-in live results through the deployed proxy | verify | Release team | <owner/repo>#<n> | Open |
| 11 | Verify whether other deployed proxies exhibit the same routing failure | verify | Release team | <owner/repo>#<n> | Open |
| 12 | Make the proxy independently rollbackable to the last known good image that action 4 records | mitigate | Platform team | <owner/repo>#<n> | In progress |
| 13 | Make the review workflow a required check on security repositories; addresses: an unreviewed authentication change caused a high-severity outage; costs: every merge there waits for one review; retire when: the repositories no longer hold authentication code | prevent | Platform team | <owner/repo>#<n> | Open |
| 14 | Alert from an external synthetic probe of authenticated live queries | detect | Infrastructure team | <owner/repo>#<n> | In progress |
| 15 | Verify any scale-down impact against request and replica telemetry | verify | Platform team | <owner/repo>#<n> | Open |

## Lessons
- Deploy what was released; a deploy from a moving branch ships every merge
  since.
- A check that accepts "something answered" proves nothing; assert the exact
  status and a real payload.
- A probe that bypasses the component under change does not test it.
- Release notes can omit routing or authentication changes; test the
  consumer contract.
- A rule that depends on someone choosing to ask for review is not a rule;
  enforce it.
- Have a rollback you can run without building the thing that is broken.
- "Healthy" in a report must name what was and was not checked.

## Redaction note
Generalized: product, repository and host names, people and agent identities,
run, job and change-request identifiers, deployment identifiers, and internal
coordination details. Action owners and issue links are placeholders.
