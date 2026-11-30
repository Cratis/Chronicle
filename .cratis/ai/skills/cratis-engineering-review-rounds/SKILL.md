---
name: cratis-engineering-review-rounds
description: Use when scheduling a whole-change review or a delta after corrections. Not for applying review criteria (use cratis-code-review).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-engineering-review-rounds/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Review the change, then its corrections

Where installed with `cratis/review`, read the `review-reports` rule before
choosing reviewers or reporting findings. Its report shape, verdicts, scope
limits, and reviewer independence apply to every round. This skill schedules reviews; it does not
replace the criteria in `cratis-code-review` (in `cratis/review`) or specialist review skills.

**Blocking** means a must-fix finding in **Blockers**, yielding **Changes
requested**. **Advisory** means a non-blocking finding in **Suggestions**. An
advisory preference is not a merge gate. Missing required evidence yields
**Incomplete**, not approval; retain that gap until it is resolved.

## Budget the review

- Schedule independent review when the changed contract, its tier (Tier A always),
  repository policy or an explicit request calls for it; honor requested depth and
  all required security review. Being a branch or a lane does not by itself call
  for review. Run one complete review of the change; a clean required review ends review.
  Open a follow-up only for a named blocker fix, a newly introduced in-scope
  risk, or a missing required slot. Cover only that correction, risk, or gap.
  Advisories, non-normative wording changes, or a new SHA alone do not open a round.
  A certified item is never re-reviewed whole.
- For a release train, review glue only: recreate the merge of the certified
  item heads and review `git diff <that merge> <train head>` (merge resolutions,
  fix-ups; for main merges, the conflict resolutions). Item reviews are not an
  integration pass; the train's gate and CI still run on the merged state.
- Start with focused verification; required gates must pass before approval.
  Do not launch duplicate gates for review.
- Keep a review log at the path the coordinator names, default
  `review-log.tsv` in the ignored scratch folder. Append one row per
  attempt: repo, branch/PR, full base and head SHAs, run id, mode, ranges
  covered, verdict (PASS / NOT PASS / INCOMPLETE), date. An attempt is always
  recorded, but an unexamined partition never advances certified coverage.
  Rerunning a missing partition at a later head covers its original base to head
  range plus the new delta. An item is certified only with complete coverage, the
  security lens run and blockers resolved; an incomplete slot is not a pass.
- Use ordinary depth by default. Deep review needs one named risk class:
  **security**, **algorithmic**, **concurrency**, or **cross-cutting**, plus a
  one-line justification tied to the changed behavior. Data-loss exposure or
  irreversible migrations may justify cross-cutting review; merely wanting
  extra confidence does not.
- Prove migrations and deployment-sensitive behavior by running the migration
  on representative local data and exercising the relevant old/new behavior.
  Deeper inspection is not execution evidence. Follow repository test policy.

Read [round handoffs](references/round-handoffs.md) for the first whole-change round, the writer pause, and subsequent deltas.

## Stop instead of looping

Cap review at **3 rounds per work item**, normally fewer. Keep delivery and
whole-change round counts explicit; renaming the target does not reset a work
item's cap. If blockers recur, stop the fix/review loop. Make one structural
change addressing the failure class or ask the user about the approach. Use
`cratis-engineering-regression-cluster` when repeated instances share a surface.
A structural change does not authorize an automatic fourth round or waive any
required review; report the remaining blocker or required decision. Exhaustion,
cancellation and missing checks never imply approval. Publication authority,
exact-head CI, assembled-candidate, predecessor and overlap requirements remain
unchanged; a review verdict is not permission to ship.

Use the [round contract](references/round-handoffs.md#contract) when scheduling a reviewer or reusing a report.

## What breaks

- **A whole-change restart after every correction:** repeats work while losing
  the earlier blocker list and dismissals. Use a delta with the prior report.
- **Advisory becomes blocking:** a preference causes needless edits, extra
  rounds, or unwanted issues. Preserve the shared report vocabulary.
- **Deep by habit:** extra review displaces running the behavior without a
  named risk. State the risk or use ordinary depth.
- **Green by absence:** a reviewer failure or missing required proof is
  Incomplete, not a successful review with no findings.

## How it is proven

Run the repository's required gates and behavioral specifications for the
correction; successful exits are required evidence, not review substitutes.
Use the delta command above to confirm scope and verify that each earlier
finding has a disposition with evidence. The report includes Blockers,
Suggestions, Dismissed (with reason), Verdict, and Not examined, per the shared
rule. No Blockers and complete required evidence permit approval; suggestions
alone permit Approved with suggestions.

For PR descriptions and release notes, run the repository's deterministic PR
policy check when supplied and require a zero exit. Do not spend a review round
on checks the script owns.
