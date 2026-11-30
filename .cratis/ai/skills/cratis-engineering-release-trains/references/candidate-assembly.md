<!-- cratis-ai-managed: skills/cratis-engineering-release-trains/references/candidate-assembly.md -->
# Release candidate assembly

## Contents

- Authority and routing
- Open the PR once
- Choose the candidate before creating a PR
- Fold superseded PRs promptly
- Cadence, then freeze
- Replace waits with local work
- Evict, don't hold

## Authority and routing

A user's ship request authorizes its ordinary shipping steps; loading this
skill does not turn an implementation-only request into shipping. Without that
request, prepare the grouping and report the proposed next action.

Use `cratis-platform-prepare-release-pr`
for the PR body and release intent. A human confirms and merges
every major release; agent work stops at preparing the PR, even after
confirmation. Preserve commits: never squash, rebase, amend, or force-push.

Use `cratis-engineering-consolidation-guard` when folding existing PRs to prove
nothing was dropped. Use `cratis-engineering-ci-gates` for gate selection and
run handling, and `cratis-engineering-review-rounds` for proportionate review.

## Open the PR once

Each push to an open PR starts checks on shared runners. Push the branch for
backup or hand-off if needed, but open the PR only once, when the work is
verified locally and ready. Push to it again only for a correction that review
or CI found. Do not open a draft PR to see what CI says. All work goes into
the repository's one train PR (see below and `cratis-engineering-consolidation-guard`). An orchestrator
opens the one PR; a sub-agent delivers a verified branch and does not open or
push to a PR unless the request says so. Pass `--assignee @me` when creating it.

## Choose the candidate before creating a PR

1. Inspect the repository's worktrees, finished branches, and open PRs:

   ```bash
   git worktree list
   gh pr list --state open --json number,headRefName,title,author
   ```

2. Group ready deliveries under one candidate and one PR. Check with
   the person assembling an existing candidate before changing it. Independent
   work branches start from `origin/main`; work that depends on an unmerged
   candidate may start from that candidate's latest commit (see Replace waits
   with local work). Ongoing work keeps its branch.
   Do not edit another session's checkout or include its uncommitted work.
3. Prefer joining a related open PR that is still accepting deliveries, has no
   checks running, and is not being merged by another session. Agree on its
   writer, merge `origin/main` into its branch, then merge the deliveries and
   extend its release note. Do not open a competing PR while it is being cut.
4. If no candidate exists, create a branch from current `origin/main` and merge
   ready delivery branches with merge commits. Keep each logical change in its
   own commits. Return a conflicting or failing delivery for correction rather
   than guessing its intent in the assembled branch.
5. Keep one train per repository. Split only for a named major awaiting human
   confirmation, an urgent security fix authorized in writing, or an accepted
   issue reported by someone outside the organization (patch or minor), which
   ships promptly on its own release right after private security work; issues
   captured by internal bots are not outsider issues. Name the exception in the
   reviewer comment. Other unrelated or differently risky work rides a later
   train, not its own PR. Item branches get no PR, CI or
   `run-integration` label; they get local gates and a delta review.

Minimal assembly, after agreeing on the included deliveries:

```bash
git fetch origin
git switch -c release-candidate origin/main
git merge --no-ff delivery-a
git merge --no-ff delivery-b
```

Use a new branch name if `release-candidate` already exists. This example does
not authorize publication. Run the assembled gates before the shipping push.

## Fold superseded PRs promptly

Once a fold is decided within the authorized shipping scope, stop pushing to
its old branch. Close the superseded PR with a one-line reason:
`Folded into <candidate branch or PR>`; use `Will be folded into <candidate>`
when assembly is still pending. Do not wait for the candidate's push to retire
a PR that is already known to be superseded.

Move its delivered release-note bullets into the candidate's release note;
retain only issues actually delivered by the diff.
Before consolidation, check release intent and publication effects and apply
`cratis-engineering-consolidation-guard`.

Identify the exact queued or in-progress runs for the superseded head. Cancel
only runs started by this session's own superseded pushes. Never cancel a
release, publish, or deploy run, or another session's watched merge. Leave
others running and report them. Follow `cratis-engineering-ci-gates` for the
cancellation checks; folding a PR is not blanket cancellation authority.

## Cadence, then freeze

A train holds at most about 10 items, or one review slot of glue. Cut the next
train as soon as the previous one merges, or at least every 4 hours while ready
items wait. Never hold the cut for work that is not yet ready; keep items blocked
on a design decision, consumer proof, or another repository out.

After the cut, nothing joins. Late deliveries go into the next candidate.
Corrections needed to make the frozen candidate pass are not new deliveries;
rerun the affected required gates for that changed code state.
A security-fix train is sealed the same way, with no exception for urgency:
every correction gets its own review of the new head, including the security
lens, plus gate evidence for that head before the train merges.

Record the cut in one line in the reviewer comment, not the release note:
`Cut with A and B; C waits for consumer proof.` Keep local
coordination records in the ignored scratch folder, never in public release text.

## Replace waits with local work

Most waits are removable. The build queue is the only legitimate one; while
queued, do the next independent piece of work.

- Base work on a committed local candidate instead of waiting for it to reach
  main, and say which candidate commit it is based on when delivering.
- Prove against locally built packages instead of waiting for a release; see
  `cratis-engineering-local-cross-repo-verification`.
  Only the final version pin waits for the release.
- Evict a stuck or failing item instead of holding the train (next section).
- Cut a train at least every 4 hours with whatever is green.

## Evict, don't hold

If train CI or the glue review fails and the failure is attributable to one
item, revert that item out of the train with a revert commit (never rewrite
history), push once, ship the rest, and send the item to the next train after
its fix. Diagnose an unattributable failure; never evict the whole train blindly.
Merge as soon as CI is green and the review passed (majors stay with a human),
then cut the next train. A train's gate and CI run on the real merged state.
