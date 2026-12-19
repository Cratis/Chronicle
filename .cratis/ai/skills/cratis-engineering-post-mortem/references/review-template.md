<!-- cratis-ai-managed: skills/cratis-engineering-post-mortem/references/review-template.md -->
# Post-mortem review template

## Contents

- Template
- Column and value rules
- Synthetic example

Copy the template below, fill every section and delete the guidance in
parentheses. A section with nothing to say states that in one line; it is never
removed. The synthetic example at the end shows the level of detail.

## Template

```markdown
# Post-mortem: <short title>

Blameless. Status: **Draft | Final**. Times UTC. Every claim carries a
confidence: Verified, Inferred or Unverified. (State when tracker status was
read, for example "as read at write time".)

## Summary
(3–5 sentences of Verified facts: what failed, what is known about the window
and impact, what changed, how it was found. Omit unverified endpoints and
durations; explain the gaps under Evidence.)

## Status and scope
(Incident window in UTC, with end `ongoing` or `unverified` as applicable;
severity with its reason; who declared it, by role; repositories and systems
involved; review date; what is still exposed.)

## Impact
(A short text: how long, how much and how, with the measure and source of each
number; estimates say so. Remaining exposure. Mitigations that held, how each
was verified and its limits.)

**Affected**
- <who or what> (Confidence: Verified)
- <who or what> (Confidence: Inferred, from <the evidence it is derived from>)
- <who or what> (Confidence: Unverified)

## Timeline (UTC)
| Time (UTC) | Event | Source | Confidence |
|---|---|---|---|
| <date> HH:MM:SSZ | <what happened> | <link> | Verified |
| **<date> HH:MM:SSZ** | **<outage start>** | <link> | Verified |
| <date> HH:MM:SSZ | <what follows from the evidence> | <link> | Inferred (from <evidence>) |
| <date> HH:MM:SSZ | <what someone reported> | <link> | Unverified |
| **<date> HH:MM:SSZ** | **<outage end>** | <link> | Verified |

(Durations with evidence for both endpoints: total, start to fix released,
fix released to deployed. Deployment and recovery are separate events.)

## Evidence
(Every source with a stable public-safe link or a placeholder and what was read.)

**Evidence gaps:** (sources that could not be read, and what is unknown as a
result.)

## Verified facts
(Each fact followed by its source.)

## Unverified claims
- <claim> (raised by <role>). Confidence: Unverified | Inferred (from
  <evidence>). Why unverified: <reason>. How to verify: <step>.

## Detection
- <how and when it was found>
- <a reason it was not found sooner: the check that could not see it, the
  status it accepted, the signal that does not exist>

## Root causes
- **Trigger:** (the event that started it.)
- **Root cause:** **Primary** (why-chain: <effect> because <cause> because
  <cause>, until the last cause is something a change can prevent.)
- **Root cause:** (another why-chain; mark it **Primary** only if it is one of
  the main causes. A cause shared by several actions is named once.)
- **Contributing factors:** (conditions that made it worse or longer.)
- **Detection and response gaps:** (what slowed finding or fixing it.)

## What went well
- <item>

## What went poorly
- <item>

## Where we were lucky
- <item>

## Actions
| # | Action | Type | Owner | Issue | Status |
|---|---|---|---|---|---|
| 1 | <outcome, one action> | prevent | <public-safe role or team> | <owner/repo>#<n> | Open |

(Type: prevent, detect, mitigate, fix, verify or process. Status: Needs
decision, Open, In progress, Done or Declined with the reason. In a **Draft**
review the Owner may be proposed, the Status "Needs decision" and the Issue
`pending`. The review becomes **Final** only when there is evidence the
incident ended and every action has one confirmed owner and one confirmed
issue in the owning repository. Keep personal assignments in the authorized
tracker and show `<issue-link>` rather than any private issue destination.
Add Filing (`linked-existing` or `filed-new`) when an agent files actions.
One outcome and one issue per row; split a partial match into covered and
uncovered rows. A lasting gate, rule, ban or manual step
adds `addresses: …; costs: …; retire when: …` after its outcome; a hold,
freeze or override adds `expires: …; watched by: …`.)

## Lessons
- <one line, phrased as a rule that can become a gate>

## Redaction note
(Categories removed or generalized, not their values.)
```

## Column and value rules

The values each column and marker accepts (Time, Confidence, Type, Status,
Filing, Primary) are listed once, in the skill's capability catalog. A cell
outside them fails the skill's verification.

## Synthetic example

A short, fictional review that shows the shape; names are illustrative. The
worked examples `silent-backup-failure.md` and
`unintended-release-regression.md` in this folder show a full one.

```markdown
# Post-mortem: Nightly export skipped for three nights

Blameless. Status: **Final**. Times UTC. Every claim carries a confidence:
Verified, Inferred or Unverified. Tracker status as read at write time.

## Summary
The nightly export missed three runs over 55h48m (scheduler log). The job's
flag was off after the scheduler upgrade (scheduler log and deploy run). A
user reported the missing file on <date+2> at 09:12Z (support ticket). The job
was re-enabled and produced a fresh export 36 minutes later (scheduler log
and export result).

## Status and scope
Window: <date> 02:00Z to <date+2> 09:48Z. Severity: medium (stale downstream
report). Declared by the on-call engineer. Systems: the scheduler and the
export job. Review date: <review-date>. Fresh export confirmed; downstream
refresh was not checked.

## Impact
Three scheduled exports were missed over 55h48m, counted from the scheduler
log. Remaining exposure: the downstream report may still be stale.

**Affected**
- The downstream report that reads the export (Confidence: Verified)
- Two partner dashboards (Confidence: Inferred, from their read of the same
  report)

## Timeline (UTC)
| Time (UTC) | Event | Source | Confidence |
|---|---|---|---|
| <date> 01:40Z | Scheduler upgraded | deploy run link | Verified |
| **<date> 02:00Z** | **Export job did not start** | scheduler log link | Verified |
| <date+2> 09:12Z | User reports missing file | support ticket link | Verified |
| **<date+2> 09:48Z** | **Job re-enabled; fresh export confirmed** | scheduler log and export result | Verified |

Durations: total 55h48m; the fix took effect when applied.

## Evidence
- Scheduler log for the window.
- The upgrade's deploy run.
- The support ticket and the fresh export result.

**Evidence gaps:** the dashboards' access records were not read, so whether
partners viewed stale data is unknown.

## Verified facts
- The job's enabled flag was off from the upgrade until <date+2> 09:48Z
  (scheduler log).

## Unverified claims
- "The job also skipped earlier runs" (raised by the on-call engineer).
  Confidence: Unverified. Why unverified: no log of earlier runs is retained.
  How to verify: check run history exports.

## Detection
- Found by a user report at <date+2> 09:12Z, not by an alert.
- Nothing watched for a missing export: the scheduler alerts on failed runs,
  and a run that never starts does not fail.

## Root causes
- **Trigger:** the scheduler upgrade at <date> 01:40Z.
- **Root cause:** **Primary** The job did not run because its enabled flag was
  off, because the upgrade reset scheduler settings, because upgrades are not
  followed by a check that jobs are enabled.
- **Contributing factors:** none found.
- **Detection and response gaps:** no alert on a missing export.

## What went well
- The report named the missing file, so the cause was found within the hour.

## What went poorly
- Three nights passed before anyone noticed.

## Where we were lucky
- None identified.

## Actions
| # | Action | Type | Owner | Issue | Status |
|---|---|---|---|---|---|
| 1 | Alert when no export has finished in 26 hours | detect | Platform team | <owner/repo>#<n> | Open |
| 2 | Fail a scheduler upgrade that leaves a previously enabled job disabled; addresses: three missed exports; costs: one check per upgrade; retire when: the scheduler keeps settings across upgrades | prevent | Platform team | <owner/repo>#<n> | Open |

## Lessons
- An upgrade is done only when the jobs it hosts run again.
- Alert on a missing result, not only on a failed run.

## Redaction note
Generalized: the scheduler product, host names and the reporting user. Action
owners and issue links are placeholders.
```
