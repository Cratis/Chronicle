<!-- cratis-ai-managed: skills/cratis-release-notes/references/publish-repair.md -->
# Repair published notes or diagnose publication

## Repair an already-published release

Only when asked to fix a release that violates the contract:

1. Read the published body (`gh release view TAG --json body`) and the merged
   PR. Keep the facts; remove headings, review and verification lines,
   internal status and closing keywords, and turn relative links into
   `https://` URLs. Do not invent changes, versions or issue numbers.
2. Publish the corrected text with `gh release edit TAG --notes-file FILE`,
   only when the request authorizes editing that release.
   Read back the body with `gh release view TAG --json body` and compare it with the corrected text. If it differs, correct and repeat the authorized edit and readback, or report the blocker rather than claiming the repair succeeded.
3. In a repository released by `cratis/release-action`, editing a release
   does not re-run release-action, so an issue that a `(#n)` would have
   closed stays open. For each one, confirm the release
   actually delivered it. Close it by hand with a comment naming the release
   only when the request covers closing issues; otherwise list the issues as a
   proposal. Leave an issue open when the release only partly delivered it.

## Release-action batching and recovery

`release-window` defaults to `0` (one
release per PR); a positive minute window batches pending merges once the oldest
is old enough. The highest intent wins, notes merge by section with one combined
`## Summary`, and delivered `(#n)` issues still close. Reference definitions are
preserved; duplicate labels keep the first definition and warn. Missing intent
labels warn but are not permission to omit required PR labels.

`hotfix-labels` defaults to `hotfix` and bypasses the window. With a pending major,
only the merge run for the hotfix fails; scheduled/other merge runs warn and leave
the batch pending. An authorized manual Publish run with an empty version or
`0.0.0` releases everything pending; obtain the required human major confirmation
first. Inspect the workflow outputs **pull-requests** and `reason` (`batched`
or `nothing-pending`) rather than assuming every successful run released. Never turn on batching just
to clear a queue without authorization.

Check the main-step log or the step summary's
`Explanation` to see why a batch was skipped. If the window is still open, both
list the pending PRs and show the oldest merge time and when the window elapses
(in UTC). Use that time to decide whether to wait for the next scheduled Publish
run or request an authorized manual release. The post step logs the skip reason.

A release-creation 403 caused by workflow drift names the recovery:
dispatch the publish workflow from the current default branch with the PR's
release notes. Re-running the stale commit does not fix this. Other 403s keep
their original cause; do not treat every permission failure as workflow drift.

A failed run that calculated a tag claimed by another commit is a concurrent-tag
collision, not a workflow-drift 403 or a skipped batch. Confirm the commit named
in the failure owns the tag and check below that the intended change is not
already in a release. Re-run the failed workflow only when authorized and the
version was calculated: the action recalculates it from the newer release. A fixed
version would collide again. Do not use the workflow-drift recovery for this case.

Before re-running a failed or cancelled publish, check
`git merge-base --is-ancestor "$merge_commit" "$release_tag"`, with
the merged commit SHA and latest released tag. Exit 0 means the release
contains the change: do not cut another version. Exit 1 means it is not an
ancestor; any other exit means the check failed. The tag alone does not prove
it shipped: a release can be created before its
publishing jobs run. Confirm that the containing release's publish run completed
every publishing job and its packages exist before reporting it shipped;
otherwise recover that version's publishing rather than releasing again.
