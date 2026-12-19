<!-- cratis-ai-managed: skills/cratis-engineering-post-mortem/references/silent-backup-failure.md -->
# Example: backups failed silently for two months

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

**What this example shows.** A long, undetected failure caused by a monitoring
blind spot: a secondary backup stayed green while the primary one failed every
hour. It shows how to state a mitigation with its verification and limits, how
to keep a restore claim that was never tested Unverified, and how
every action ends up with one owner and one linked issue. Names are illustrative.

---

# Post-mortem: Managed snapshots did not reach ready for about 62 days

Blameless. Status: **Final**. Times UTC; `<date>` is the day of discovery and
`<date-n>` is n days earlier. A time marked approximate is never Verified.
Every claim carries a confidence: Verified, Inferred or Unverified. Tracker
status as read at write time.

## Summary
Between the `ready` snapshots on `<date-63>` at 23:00Z and `<date>` at 04:20Z,
roughly 1,500 hourly attempts ended in `error` (snapshot list). The watchdog
checked only a separate dump job (watchdog configuration). The gap was found
when the first watchdog check for the managed tool ran (watchdog log). After
storage changes, a new snapshot finished `ready` and the watchdog cleared the
finding (snapshot list and watchdog log). The latest dump passed a limited
logical restore test (restore output).

## Status and scope
Scope: failed creation of new managed snapshots. Measured gap between `ready`
completions: `<date-63>` 23:00Z to `<date>` 04:20Z. Severity: high (no new
snapshot reached `ready` for about two months). Declared by the infrastructure
engineer on discovery. Systems: the production database cluster, backup tool,
object storage and watchdog. Review date: `<review-date>`. The snapshot
creation incident is over; managed-snapshot recoverability is unverified.

## Impact
No new managed snapshot reached `ready` for about 62 days (snapshot list).
That does not show whether a previously completed snapshot could be restored.
The hourly dump job continued separately (job history). **Verified logical
restore, 03:09Z to 03:12Z:** the newest dumps restored into an isolated test
namespace; the output and restored data check show all six database groups
and an event-log tail about an hour old. **Limits:** only the tested dumps,
no change-log replay or cross-database point-in-time recovery. The dumps still
lack an off-cluster copy.

**Affected**
- Managed snapshots of the production cluster: no new `ready` completion
  during the gap (Confidence: Verified, from the snapshot list)
- The latest hourly dumps: logical restore succeeded (Confidence: Verified,
  from the scoped restore test)
- Recovery using managed snapshots, whether from before the gap or after it
  (Confidence: Unverified; none was tested)
- The feature that depends on backups is not enabled in production
  (Confidence: Verified, from deployment configuration)

## Timeline (UTC)
| Time (UTC) | Event | Source | Confidence |
|---|---|---|---|
| **<date-63> 23:00Z** | **Last `ready` snapshot before the measured gap** | Backup tool list | Verified |
| <date-62> (approximate) | Backup tooling and database changed in the same rollout, including a change of storage client | Deploy history | Unverified (exact times not anchored) |
| <date-62> onward (hourly, approximate) | Hourly snapshots end in `error` | Backup tool list | Unverified (episode start not anchored) |
| <date-62> to <date> 02:52Z (approximate; whole window) | The watchdog monitors only the dump job; no check exists for the managed tool, so no alert was possible | Watchdog configuration | Unverified (time not anchored) |
| <date-48> and <date-33> (approximate) | Two earlier watchdog jobs are in a Failed state; whether the watchdog was down while backups failed | Job list | Unverified |
| <date> about 02:52Z (approximate) | Deploy of the tool upgrade plus the first watchdog check for the managed tool, every 5 minutes, alerting by mail and chat for new findings | Deploy run | Unverified (approximate time) |
| <date> after 02:52Z (approximate) | An on-demand backup fails in 43 seconds with a `PutObject` 400 checksum mismatch | Backup tool log | Unverified (time not anchored) |
| <date> 03:09Z to 03:12Z | Restore test of the dumps into a scratch namespace: pass | Restore command output | Verified |
| <date> after 03:12Z (approximate) | Storage type changed to the S3-compatible client; merged and deployed | Change request | Unverified (time not anchored) |
| <date> 03:13Z | Operator-triggered resync walks the whole bucket root, because no prefix is set. It holds the tool's lock and blocks backups; the agent is busy, not hung | Backup tool log | Verified |
| <date> before 04:09Z (approximate) | New empty storage prefix deployed; old objects left unlisted in the bucket root. Lock cleared by restarting the agents on two pods, then a one-second forced resync | Change request, tool status | Unverified (time not anchored) |
| **<date> 04:20:04Z** | **First new snapshot finished `ready`; watchdog finding cleared** | Backup tool list, watchdog log | Verified |

Measured gap: 62d 5h20m between `ready` completions. This does not measure
loss of restore capability. Discovery-to-completion is not computed because
the discovery time is approximate.

## Evidence
- Backup tool status and snapshot list, read through its CLI.
- Watchdog configuration and job list.
- Deploy runs and change requests for the three fixes.
- Hourly dump job history, restore output and restored data check.

**Evidence gaps:** the exact first failure time; why two watchdog jobs failed;
any managed-snapshot restore results.

## Verified facts
- Every recorded snapshot between the two `ready` snapshots has status
  `error` (backup tool list).
- The watchdog had no managed-tool check before the deploy (watchdog
  configuration).
- A new snapshot completed `ready` after the storage changes (deploy records
  and backup tool list).

## Unverified claims
- The new `ready` snapshot restores correctly (raised by the infrastructure
  engineer). Confidence: Unverified. Why unverified: only the separate dump
  was restored. How to verify: run a restore drill with the new snapshot.
- Snapshots from before the gap cannot be restored (raised by the
  infrastructure engineer). Confidence: Unverified. Why unverified: later
  failures do not establish whether earlier snapshots restore. How to verify:
  test a retained pre-gap snapshot in isolation against the intended recovery
  configuration.
- The two failed watchdog jobs hid the gap (raised by a reviewer). Confidence:
  Unverified. Why unverified: job logs are gone. How to verify: inspect
  retained job history, or accept as unknown.

## Detection
Found by adding a check after an unrelated review of the backup setup, not by
an alert. Why it was not found sooner:
1. Monitoring covered the wrong mechanism. The watchdog checked only the dump
   job; the managed tool had no check.
2. The combined tooling and database rollout had no check that a backup
   completes and restores.
3. No restore test existed, so a `ready` to `error` flip had no second signal.
4. Two failed watchdog jobs were not surfaced. Whether this affected detection
   is Unverified.

## Root causes
- **Trigger:** a combined backup tooling and database rollout.
- **Root cause 1:** **Primary** At discovery, snapshot creation failed because
  storage rejected the tool's uploads, because the client sent a checksum the
  storage did not accept. Confidence: Inferred, from the checksum error and
  new snapshots succeeding after the storage changes; this does not establish
  the cause of every earlier failure.
- **Root cause 2:** **Primary** The failure stayed unseen because the watchdog
  watched the wrong signal (the dump job's success), because backup health was
  defined as the existence of dumps, not the age of the last successful
  snapshot of the managed tool.
- **Contributing factors:**
  - The post-fix resync stall had its own cause: the new storage config had no
    prefix, so the tool walked the whole bucket root.
- **Detection and response gaps:** no alert on backup age; findings that stay
  open are repeated but never escalated.

## What went well
- The new watchdog check fired correctly once it ran.
- The dump job kept running, and the latest dump passed the restore test.
- After the storage changes, a new snapshot reached `ready` and the watchdog
  cleared its finding.

## What went poorly
- About two months without a new `ready` managed snapshot.
- Monitoring the dump job hid the snapshot failures.

## Where we were lucky
- A recent dump was available for the limited restore test.

## Actions
| # | Action | Type | Owner | Issue | Status |
|---|---|---|---|---|---|
| 1 | Test restoration from a retained pre-gap snapshot in isolation | verify | Infrastructure team | <owner/repo>#<n> | Open |
| 2 | Add a watchdog check for the managed backup tool | detect | Infrastructure team | <owner/repo>#<n> | Done |
| 3 | Set the storage type to the S3-compatible client | fix | Infrastructure team | <owner/repo>#<n> | Done |
| 4 | Move backups to an empty dedicated storage prefix | fix | Infrastructure team | <owner/repo>#<n> | Done |
| 5 | Restore the latest dumps into an isolated test namespace | verify | Infrastructure team | <owner/repo>#<n> | Done (pass) |
| 6 | Automate a managed-tool restore drill that checks restored data | verify | Infrastructure team | <owner/repo>#<n> | Open |
| 7 | Inventory abandoned backup artifacts before any cleanup | verify | Infrastructure team | <owner/repo>#<n> | Open |
| 8 | Alert when a watchdog job fails | detect | Infrastructure team | <owner/repo>#<n> | Open |
| 9 | Escalate a watchdog finding open for more than 24 hours, from its recorded first-seen time | detect | Infrastructure team | <owner/repo>#<n> | Open |
| 10 | Fix the dependent feature before enabling it in production | prevent | Platform team | <owner/repo>#<n> | Open, before enable |
| 11 | Create the key pair for off-cluster encryption | prevent | Security team | <owner/repo>#<n> | Open |
| 12 | Copy the hourly dumps off-cluster, encrypted | prevent | Infrastructure team | <owner/repo>#<n> | Open, after action 11 |
| 13 | Manually verify each backup-tool or database rollout with a new backup and restore; addresses: 62 days without a new ready snapshot; costs: one restore drill per rollout; retire when: the automated drill (action 6) runs after every rollout | verify | Infrastructure team | <owner/repo>#<n> | Open |

## Lessons
- Monitoring must cover every backup mechanism in use.
- Alert on the age of the last successful backup; verify recoverability with
  a restore test.
- A finding that stays open needs escalation, not only repeat alerts.
- Verify backup tooling and database changes separately so a failed restore
  can be traced to the change that caused it.
- Give object storage a dedicated prefix; a resync of an unprefixed bucket
  walks everything in it.
- Keep a copy outside the failure domain of the cluster.

## Redaction note
Generalized: product, provider and host names, snapshot identifiers, counts
that do not carry the lesson, tracker identifiers and personal names. Action owners and issue links are
placeholders.
