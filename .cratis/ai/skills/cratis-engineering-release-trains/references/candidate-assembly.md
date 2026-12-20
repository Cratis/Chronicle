<!-- cratis-ai-managed: skills/cratis-engineering-release-trains/references/candidate-assembly.md -->
# Release candidate assembly

## Contents

- Open the pull request once
- Join an open train
- Verify delivery ancestry and scope
- When a second train is allowed
- Fold superseded pull requests promptly
- Cadence, cut and freeze
- Replace waits with local work
- Evict, don't hold

## Open the pull request once

A push to an open pull request can start checks on shared runners. Push a
branch for backup or handoff if needed, but open the pull request only once,
when the work is verified locally and ready. After the cut, push to it again
only for a correction: fix the full set, rerun the required gates and push
once. Do not open a draft to see what CI says; a workflow eligible to run
release-action on the PR can publish prerelease packages.

Item branches get no pull request, no CI run and no requested-integration label;
they get local gates and a delta review.

## Join an open train

Prefer joining a related open train that has not been cut, has no checks
running and is not being merged by another session. Check with the person
assembling it before changing it and agree on one writer. That writer merges
freshly fetched `origin/main` into its branch, verifies and merges deliveries,
recalculates the release intent and note, and reruns the gates. If the train is
sealed, stage the next train locally; do not push it for shipping or open
another PR unless a split exception applies.

## Verify delivery ancestry and scope

Independent work branches start from `origin/main`. Dependent work can use a
local candidate as a development base, but hold the delivery until the
prerequisite has merged to main and its changes are still present. Hold it if
the prerequisite was evicted, even if the prerequisite's commits are now
reachable through a later merge of the reverted train.

Pin the certified delivery heads and record their declared base SHAs and
prerequisites. Use `git merge-base --is-ancestor <prerequisite-sha> origin/main`
to corroborate a landed prerequisite; a nonzero result is not proof. Before
adding each item, inspect `git log --graph --oneline HEAD..<delivery-sha>` on
the candidate to account for every commit the merge would make reachable.
Hold the item if it brings in an unapproved commit or a prerequisite that has
not landed. Ask its owner for a clean reviewed delivery rather than merging
uncertain history.

After assembly and any correction, inspect the entire PR diff from the
candidate's merge base with fresh main (`git diff <merge-base> HEAD`). Match
it to the approved item diffs and reviewed glue. One first-parent merge can
import an entire other train; count merges to locate items, not to prove
scope. For example, if B is based on an unmerged major train A, hold B even if
it looks like a patch on top of A. After A lands, check that B brings only its
approved delta before adding it.

## When a second train is allowed

Keep one train per repository. Split only for:

- a named major awaiting human confirmation;
- an urgent security fix authorized in writing;
- an accepted issue reported by someone outside the organization (patch or
  minor), which ships promptly on its own release right after private security
  work. Issues captured by internal bots are not outsider issues.

Name the exception in a one-line reviewer comment on the pull request. Other
unrelated or differently risky work rides a later train, not its own pull
request.

In a repository that batches releases, an urgent security train also carries
the repository's `hotfix` label beside its intent label. If the merge triggers
Publish, it bypasses the batch window and includes everything already pending
on main. A pending `major` blocks the hotfix publish; hand that case to a human.
Check for actual publication rather than inferring it from the label.

## Fold superseded pull requests promptly

Once a fold is decided within the authorized shipping scope, stop pushing to
the old branch. Close the superseded pull request with a one-line reason and
keep its branch:

```bash
gh pr close <n> --comment "Shipped in #<train pull request>"
```

Use `Will be folded into <candidate>` while assembly is still pending. Do not
wait for the candidate's push to retire a pull request already known to be
superseded. Never leave a folded pull request open when the train merges: the
final merge gate closes any that remain with `Shipped in #<train>`.

Move its delivered release-note bullets into the candidate's release note and
keep only the issues the diff actually delivers. Recalculate intent from the
resulting candidate diff, run the checker on the proposed body and label, and
verify the actual edits if a train PR exists. Closing an unmerged pull request
does not cut a stable release through release-action, but other workflows can
react to the close. Check release intent and publication effects first and use
`cratis-engineering-consolidation-guard`.

Identify the exact queued or in-progress runs for the superseded head. Cancel
only runs started by this session's own superseded pushes. Never cancel a
release, publish or deploy run, or another session's watched merge; leave
others running and report them. Folding a pull request is not blanket
cancellation authority: follow `cratis-engineering-ci-gates` for the checks
before cancelling.

## Cadence, cut and freeze

A train holds at most about ten items, or one review slot of glue. Cut the next
train as soon as the previous one merges, or at least every four hours while
ready items wait. Never hold the cut for work that is not ready; keep items
blocked on a design decision, consumer proof or another repository out.

After the cut, nothing joins. Late deliveries go into the next candidate.
Corrections needed to make the frozen candidate pass are not new deliveries;
rerun the affected required gates for that changed code state. A security-fix
train is sealed the same way, with no exception for urgency: every correction
gets its own review of the new head, including the security lens, plus gate
evidence for that head before the train merges.

Record the cut as one reviewer comment, not in the release note:
`Cut with A and B; C waits for consumer proof.` Keep local coordination records
in the ignored scratch folder, never in public release text.

## Replace waits with local work

While checks or prerequisites are outstanding, do the next independent piece
of work or develop locally without trying to ship the dependent item.

- Base dependent work on a committed local candidate instead of waiting to
  start (`git switch -c <work> <candidate-sha>`). Declare its base and hold
  delivery until the prerequisite actually lands.
- Prove against locally built packages instead of waiting for a release; see
  `cratis-engineering-local-cross-repo-verification`. Only the final version pin
  waits for the release.
- Evict a stuck or failing item instead of holding the train (next section).
- Cut a train at least every four hours with whatever is green.

## Evict, don't hold

If train CI or the glue review fails and the failure is attributable to one
item, hold any waiting dependent deliveries. Revert any included dependents
first, in reverse dependency order, then revert the failing item. Never
rewrite history:

```bash
git log --first-parent --merges --oneline origin/main..HEAD
git revert -m 1 <item-merge-sha>
```

`-m 1` keeps the train's side of the merge and removes what the item brought
in; repeat for each affected merge. Recheck the resulting diff against the
remaining deliveries. Remove evicted items' bullets and issue references so
publication cannot close undelivered issues, and recalculate intent from the
remaining diff. Check and update the body and label of any open train PR, then
verify both edits. Rerun the affected gates and glue review, record the new
tested SHA and push once. Diagnose a failure that no single item explains;
never evict the whole train blindly. Handle a suspected flaky test with
`cratis-engineering-ci-gates`, not by eviction.

The revert stays in history, so merging the same item branch into a later train
brings nothing back. Re-land it after its fix by reverting the revert
(`git revert <revert-sha>`) and then merging the fix, and apply
`cratis-engineering-consolidation-guard` to prove nothing was dropped.

Apply the ship bar and final merge gate to the remaining train. A major stays
with a human; cut the next train only after confirmed merge.
