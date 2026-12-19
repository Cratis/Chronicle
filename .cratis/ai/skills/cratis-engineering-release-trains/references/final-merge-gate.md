<!-- cratis-ai-managed: skills/cratis-engineering-release-trains/references/final-merge-gate.md -->
# Final merge gate

## Contents

- Main overlap
- Readiness before a merge or queue write
- Submit by the applicable route
- Confirm what happened
- Close folded pull requests first

## Main overlap

Fetch the target repository's default branch (`origin/main` here), pin its tip,
and compare both sides to their merge base. Use the full tested SHA in
`tested_sha` and an existing ignored scratch directory in `scratch`. This
example uses Bash and Python 3 to compare exact path bytes on any platform.

```bash
git fetch origin &&
  main_tip=$(git rev-parse origin/main) &&
  base=$(git merge-base "$tested_sha" "$main_tip") &&
  git diff --no-renames --name-only -z "$base" "$tested_sha" > "$scratch/candidate-paths" &&
  git diff --no-renames --name-only -z "$base" "$main_tip" > "$scratch/main-paths" &&
  python3 - "$scratch/candidate-paths" "$scratch/main-paths" <<'PY'
from pathlib import Path
import sys

candidate, main = (set(Path(p).read_bytes().split(b"\0")) - {b""} for p in sys.argv[1:])
overlap = candidate & main
for path in sorted(overlap):
    print(repr(path))
raise SystemExit(bool(overlap))
PY
```

Exit 0 proves no path overlap. An overlap lists paths (with special characters
escaped). A rename counts as changes to both the old and new paths. On
intersection, merge the refreshed base into the candidate, glue-review the
result and require fresh local and CI evidence for the new head. On a failed
fetch, merge-base lookup, diff or comparison, stop: no output is not proof.

## Readiness before a merge or queue write

Use this gate for any authorized train merge. In multi-lane delivery, also
satisfy the merge turn, predecessor and publication checks in
`cratis-orchestration-merge-gates`. Do not submit if any condition is unproved.

1. Reapply the ship bar to the live PR, including fresh Main overlap and
   conversations. Require an open, non-draft PR targeting the expected base,
   satisfied branch protection and reviews, and no auto-merge request already
   pending. Recheck the actual title, body and exactly one intended label; run
   the installed checker on the current metadata. A major goes to a human
   before either merge route; no agent merge or queue write.
2. Match the live `headRefOid` to the locally gated and reviewed SHA. Use
   Exact-run verification in `cratis-engineering-ci-gates` to reconcile each
   required result, including `policy / verify` for the current metadata, to
   the PR and tested head. A synthetic merge commit is evidence only when it
   is tied to that head and expected event. An old green run is not proof.
3. Read `gh pr checks <pr> --required --json name,workflow,bucket`. Account for
   every expected check: `pass` is green; GitHub accepts `skipping` (skipped
   or neutral) but it is usable only when policy allows the missing work.
   `fail`, `pending`, `cancel`, missing checks or unproven coverage all stop
   the write. Neither the JSON command nor plain `gh pr checks` proves success
   by exit status alone. Reread the PR after checking; if its head or relevant
   metadata changed, repeat the gate. Keep metadata fixed while merging.
4. Identify the route. Read the PR's `isMergeQueueEnabled`, `isInMergeQueue`
   and `mergeQueueEntry { state }` with GitHub GraphQL, and the target branch's
   merge rules. Proceed directly only if there is no queue and a merge commit
   is allowed. If a queue is required, check that its `merge_queue` rule uses
   `merge_method: MERGE` (read branch rules with `gh api
   "repos/$repo/rules/branches/$base_branch"` for this base, with the branch
   name URL-encoded as a path segment). If already queued, don't submit again;
   check progress. If the route or method is unclear or incompatible, stop.
5. Close every pull request folded into the train that is still open, with
   `gh pr close <n> --comment "Shipped in #<train>"`, and confirm each reads
   `CLOSED`. If one is still open when the train merges, GitHub marks it as
   merged and fires `pull_request: closed` with `merged == true`. A release
   workflow cannot tell that event from a real merge, so each one queues a
   release run of its own: one train once queued 34 such runs behind its real
   release, all cancelled by hand. A pull request closed without merging
   does not satisfy a `merged == true` release condition, though other
   workflows can still react to the close. If the train is abandoned, reopen them.

## Submit by the applicable route

Only after all readiness conditions pass, make one SHA-bound write. Here
`pr_id` is the PR node ID from `gh pr view <pr> --json id --jq .id`, `host` is
the PR's GitHub hostname, and `tested_sha` is the same full SHA as above.

**No queue: merge directly.** Use the merge mutation (its default creates a
merge commit), not auto-merge:

```bash
gh api --hostname "$host" graphql -f id="$pr_id" -f sha="$tested_sha" -f query='
mutation($id: ID!, $sha: GitObjectID!) {
  mergePullRequest(input: {pullRequestId: $id, expectedHeadOid: $sha}) {
    pullRequest { state }
  }
}'
```

**Queue required: enqueue only.** Do not use `gh pr merge` here: GitHub CLI
can enable auto-merge instead of enqueueing when requirements are pending.
Use the queue write, which does not request auto-merge:

```bash
gh api --hostname "$host" graphql -f id="$pr_id" -f sha="$tested_sha" -f query='
mutation($id: ID!, $sha: GitObjectID!) {
  enqueuePullRequest(input: {pullRequestId: $id, expectedHeadOid: $sha}) {
    mergeQueueEntry { state }
  }
}'
```

If the host rejects the write, the SHA moved, or the outcome is unclear, stop
and read the PR state. Never retry without the expected SHA or bypass protection.

## Confirm what happened

Read `gh pr view <pr> --json state,mergeCommit`. Require `MERGED` and confirm
that the reported commit has multiple parents (fetch it and inspect it with
`git rev-list --parents -n 1 <merge-sha>`) before advancing the train. Queue
admission is not a merge: the queue
checks the combined group and can reject it. Use the repository's bounded wait
or hand off the queue state. If the head or release decision changes while queued,
stop and coordinate a safe withdrawal before any replacement submission; if the
queue rejects the PR or it leaves without merging, report the blocker. A merge
is not proof of batch entry or publication.

## Close folded pull requests first

Close every folded pull request with a "Shipped in #<train>" comment before the train merges. GitHub marks a still-open folded pull request as merged when the train lands and fires a closed event with merged true, queuing one release run each (Direct once queued 34). If the train is abandoned, reopen them.
