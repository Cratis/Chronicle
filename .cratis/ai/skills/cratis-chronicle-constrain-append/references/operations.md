<!-- cratis-ai-managed: skills/cratis-chronicle-constrain-append/references/operations.md -->
# Operating constraint indexes

Language-neutral. How to request a rebuild from an application is in `references/<language>.md`.

## Contents

- [A rule added or changed on stored events](#a-rule-added-or-changed-on-stored-events)
- [The skipped-duplicates report](#the-skipped-duplicates-report)
- [A rebuild that does not finish](#a-rebuild-that-does-not-finish)
- [Revised events](#revised-events)
- [Upgrading a kernel that holds unique claims](#upgrading-a-kernel-that-holds-unique-claims)

## A rule added or changed on stored events

What registration does with history depends on the kind of rule:

| Rule | On registration |
| --- | --- |
| Unique property rule, new or changed | The kernel starts a reindex job for each sequence that holds events and that the rule newly covers or whose index the change affects, and rebuilds the index from the events in log order |
| Unique property rule, unchanged | Nothing. Registering the same definitions again is not a rebuild |
| Unique event type rule | Nothing to rebuild: it keeps no index and judges the next append against the source's stored events |
| Closing rule | History is ignored. Request a rebuild to apply past closing and reopening events |

A property rule counts as changed when its claiming or removal events or properties, case comparison, retention mode or scope differ, or when its sequence selection now covers a sequence it did not cover before. A selection that only grew rebuilds the newly covered sequences and leaves the ones it already covered alone. Narrowing the selection rebuilds nothing.

While a unique property index rebuilds, appends governed by that index are refused with the unavailable-index error and store nothing; retry the unchanged append after a delay. Appends the index does not govern continue, and a rebuild of closure rules alone refuses no append.

Default procedure after deploying a new or changed property rule to a store that holds events:

1. Find the reindex job for each namespace and affected sequence and follow it to `CompletedSuccessfully`. Registration does not wait for it and does not fail when the job cannot start. If no job appears for a sequence that holds governed events, request the rebuild explicitly.
2. Read the progress message of the job's reindex step for skipped duplicates (next section).
3. Prove contention with an append in each namespace.

## The skipped-duplicates report

A rebuild does not fail on history that already breaks the rule. When storage rejects a claim because it collides with one already rebuilt, the kernel logs a warning, does not write that claim and continues. The first historical claimant keeps the value until an event releases or replaces it.

The progress message of the job's reindex step, not of the job itself, reports the skips per constraint, for example `Skipped 3 duplicate claims: UniqueEmail=2, UniqueName=1`. It holds constraint names and counts only: no values, hashes or claimant identities. The counts are rejected claim writes, not sources or values. A rebuild without collisions leaves the message unchanged, so a clean message on a step of a job that reached `CompletedSuccessfully` means storage rejected no claim; it does not describe values that history claimed twice and later released. Only rejected writes are skipped and counted: storage that has fallen back to a non-unique index can accept a colliding claim without reporting it, so prove contention as well.

For each reported constraint, find the sources that share a value from the events or a read model, decide in the domain which one keeps it, and record that with events: the others take another value or release theirs. A source whose colliding claim was not written does not hold that value. When that claim was a change of value, the source's previous claim can still stand, so do not assume it holds nothing. If the domain gives the value to such a source, first release the current owner's claim with an event, then append a fresh claim for the chosen source.

## A rebuild that does not finish

Symptoms: governed appends keep returning the unavailable-index error, the gauge `chronicle-event-sequences-constraint-indexes-rebuilding` stays above zero, and every 5 minutes the kernel logs a line that starts with `Constraint rebuild` and contains `is still holding`.

The kernel refuses governed appends on purpose: accepting them against an incomplete index would let duplicates in. About every 30 seconds it checks the reindex job step. Once the step has ended (failed, stopped, completed or removed) it releases the rebuild and catches the index up from the event sequence before governed appends resume. A warning that starts with `Constraint index rebuild terminal handoff failed` or `Constraint index rebuild cancellation handoff failed` means the step could not hand over; the same check recovers it.

- Default: wait and follow the job. Do not restart the kernel to hurry a running rebuild.
- Restart the kernel only when the `still holding` line ends with `restart the Kernel to recover`. The kernel adds that when it cannot tell whether the step is alive: the step is `unreadable`, the rebuild has `no job` (for example a step started by an earlier kernel version), or a finished step has `missing or inconsistent status history`. The restart is safe: the index is caught up from the event sequence before governed appends resume.
- A job that ended as `Failed` or `CompletedWithFailures` did not confirm successful completion; do not rely on the index or on its skipped-duplicates report. Read its steps for the cause, fix it, then request the rebuild again. A missing schema for a claiming or removal event type fails the rebuild.

## Revised events

Revising a constrained event schedules a refold: the index is refolded from the revised position before the next governed append. A revision is not validated against the rule, so the refold does not guarantee the source the revised value: when another source already holds it, that source keeps it. Check the outcome with an append or a read model rather than assuming the claim transferred. For a rule that retains each value, the value the old content held is released only when the revising source owns it and the claim was made by that same event; a claim on that value made by another event is kept. Kernels from before this behaviour left the old claim in place. If constrained events were revised on such a kernel, rebuild that constraint's index once after upgrading; the stale claims are then released.

## Upgrading a kernel that holds unique claims

Edge case: upgrading from a kernel that may have persisted unhashed claims. General upgrade order and rollback are in the `cratis-chronicle-deploy-kernel` (where installed) skill, `references/upgrade-and-recovery.md`.

1. Back up every namespace database before starting the new kernel.
2. Start the new kernel. Its startup patch permanently deletes every unique claim whose stored value is not a 64-character lowercase hexadecimal hash, for all sequences and scopes and for both retention modes. The match is case-sensitive, so an uppercase value is deleted too. In-memory storage has nothing to clean.
3. Unless every stored claim is known to have been a hash already, request a rebuild for each namespace and sequence and follow each job to `CompletedSuccessfully`. The rebuild recreates the claims from the events with current hashes; governed appends are refused while it runs.
4. Read each job's skipped-duplicates report and prove contention.

Facts to plan around:

- Between the upgrade and the rebuild, a deleted claim does not stop another source from taking the value. Rebuild before reopening the store to writers when that matters.
- A downgrade does not bring the deleted claims back, and neither does a rebuild: it derives new claims from history. To roll back, stop the kernels and restore the backup.
- A patch that fails during cleanup or schema update is not recorded as done; starting the kernel again retries it safely.
- Duplicate claims that already have the hash shape are kept. Storage then falls back to a non-unique index and logs a warning, so verify contention after the upgrade.
