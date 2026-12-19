<!-- cratis-ai-managed: skills/cratis-engineering-issue-hygiene/references/issue-disposition.md -->
# Issue disposition and audit

## Contents

- Make the open-issue count go down
- Attachment recovery
- Write release notes for the owning closer
- End-of-work audit

## Make the open-issue count go down

1. **Fix before filing.** Fix a small, in-scope finding in the same files and
   risk area as the active change. Do not widen scope to improve the count.
   Review advisories are fixed cheaply inline or dropped, not filed as issues.
2. **File only when needed and authorized.** A real defect that cannot be fixed
   now, or a follow-up a delivery truly requires, may need an issue. Search open
   and closed issues first, in the repository and, when the finding may belong
   elsewhere, across the organization (the duplicate searches under Read and
   verify in the skill). Reuse an existing issue instead of
   duplicating it; comment only when that effect is authorized and adds
   necessary context.
3. **Keep every issue generic**: no customer or customer-of-customer names, ever.
   Group related findings into one checklist issue per area. Follow the
   repository's issue template and include concrete, testable
   `## Acceptance criteria`. No speculative hardening, ideas or "investigate
   later" issues. If filing is outside the request, list necessary follow-ups in
   the report instead of creating them.
4. **Close what is done**, through the owning mechanism below. Partial delivery
   stays open with exactly what remains. Do not manufacture completion or create
   extra issues merely to move unfinished scope elsewhere.
5. **Prefer bounded issues** that can be finished completely over starting large
   epics. Report completed dispositions, not how many new issues were produced.

## Attachment recovery

`--attach` takes images or videos; repeat it for multiple files (up to 50).
A matching Markdown file reference in the draft is replaced with an uploaded
URL; otherwise the attachment is appended. References in a `--body-file`
resolve relative to its directory, then the working directory. An image
reference keeps the draft's alt text; do not supply alt text for video.

If all uploads fail, the CLI does not write the issue or comment. If only
some fail, it can write with the successful uploads and still exit nonzero.
Uploads can also succeed even when the subsequent write fails. Before any
retry, inspect the returned URL if present and re-read the issue or recent
issues in the target repository. Do not recreate an issue or repost an event
that exists. If necessary and authorized, append a new comment linking the
existing record and adding only the missing, scanned and redacted media. If
the write did not land, retry only after resolving the failure and accounting
for any assets already uploaded. If the result is uncertain, stop and report it.

## Write release notes for the owning closer

`cratis-commits-and-pull-requests` owns PR description form. Where
`cratis/release-action` owns closure, end the bullet delivering the whole
issue with `(#n)` only when closure is authorized. Use `(part of #n)` or
`see #n` when it must stay open. Do not introduce GitHub closing keywords in
PR descriptions or commit messages or link the issue for merge-time closure:
GitHub can close it at default-branch merge without the release action.

**The trailing bullet is the convention, not the parser boundary.** The action
scans its own note text after stripping recognized HTML comments, fenced code
and inline code. It can match the parenthesized same-repository issue number
mid-sentence or in indented code. Never use a real issue number in that form as
an example or aside, or rely on markup to protect an issue that must stay open.
Plain mentions, grouped numbers in one pair of parentheses and cross-repository
references are not closing markers. An already-closed issue or a pull request
with that number is skipped.

Check which notes the release run actually used:

- **Automatic, single PR:** the action takes the selected merged PR's body.
  A `no-release` label or missing or conflicting release intents prevents this
  path from releasing. A PR prerelease can publish artifacts but creates no
  GitHub release and runs no issue closure.
- **Batched:** inspect the included PRs and aggregate notes. The batch can
  include an unlabeled PR when another supplies release intent; it excludes
  `no-release` PRs from the aggregate notes. Nothing closes via the action
  while the batch still waits. A manual run of the pending batch is still a batch.
- **Explicit release:** a supplied version that forces a release uses that run's
  `release-notes` input, not necessarily any PR description. An explicit
  prerelease can create a GitHub prerelease and run closure; that is not proof
  of stable delivery. If the action has no notes after stripping comments,
  GitHub may generate a release body, but that generated text is not scanned.

After creating the release, the action attempts a `Closed by release **<tag>**.`
comment and a `completed` closure for each matching open issue. It skips closure
if `close-resolved-issues` is disabled; the action token must be able to write
issues (`issues: write` for the workflow token). An API failure warns without
failing the release and can leave the comment without the closure. Editing
notes later or rerunning against the already-created release does not replay
closure.

## End-of-work audit

1. **Read the actual records.** List the issues touched, not just assignments.
   Re-read each issue and its delivering PRs. Verify scope against acceptance
   criteria and actual outcomes; no required PR may still be unmerged, reverted
   or failing for the issue to be Done.
2. **Verify delivery separately from issue closure.** When publication is
   required, identify the published stable release whose tag contains the
   delivering merge commit(s) (see Read and verify in the skill). Check the
   publishing run for that tag and that all required artifacts for it are
   available from their intended registries or distribution channels. A release
   can exist and the issue can already be closed while a downstream package
   job is still pending or has failed. A green release-creation job, newer tag
   or prerelease alone is not delivery evidence.
3. **Classify before recovering.** Check the effective workflow, its logs,
   actual release notes, PR links and issue state and reason:
   - **Pending or blocked publication:** an uncut batch, missing containing
     stable tag or pending, skipped or failed required artifact job is not
     Done. Report what is missing, even if automation closed the issue; do
     not manually complete it. Identify a failed or skipped release trigger
     as a blocker, not deliberate non-publication.
   - **Missed release closure:** delivery is verified, but an issue that
     should have closed is open after the action had its chance. Report the
     cause, such as a missing marker in the scanned notes, disabled closure or
     a permission warning. Do not change notes or rerun the existing release
     to make it close. Manually complete only with authority and no owning
     closer still pending.
   - **Merge-owned closure:** where the repository uses GitHub links or closing
     keywords, verify the default-branch merge and the actual issue state.
     If an expected closure failed, report why before any authorized manual
     recovery; first confirm full delivery, including publication when required.
   - **No automatic closer:** only when the actual repository workflow has
     none for this delivery. Verify the agreed outcome is available (for
     example, a merged change intentionally marked `no-release` with no
     required publication). Absence of release-action does not itself mean
     there is no publication or merge-owned closure. Use manual completion
     only when the request authorizes it and delivery is verified.
4. **Record only the authorized outcome.** For manual `completed`, add a Done
   comment with a public delivery link. For `duplicate`, verify the canonical
   issue; for `not planned`, explain why and link what superseded it when
   applicable. Re-read `state` and `stateReason` after a write. For partial or
   uncertain work, leave the issue open with an authorized new Paused or Blocked
   comment, or propose the event in the report. Do not edit legacy status text.
5. **Reconcile follow-ups and report.** Reuse existing issues where possible;
   distinguish verified deliveries, publication or closure gaps and unfinished
   scope without publishing local paths or harness details.
