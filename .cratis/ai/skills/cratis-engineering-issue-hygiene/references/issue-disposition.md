<!-- cratis-ai-managed: skills/cratis-engineering-issue-hygiene/references/issue-disposition.md -->
# Issue disposition and audit

## Make the open-issue count go down

1. **Fix before filing.** Fix a small, in-scope finding in the same files and
   risk area as the active change. Do not widen scope to improve the count.
   Review advisories are fixed cheaply inline or dropped, not filed as issues.
2. **File only when needed and authorized.** A real defect that cannot be fixed
   now, or a follow-up delivery truly requires, may need an issue. Search open
   and closed issues first, for example
   `gh issue list --repo OWNER/REPO --state all --search "<area> in:title,body"`.
   Reuse an existing issue instead of duplicating it; comment only when that
   effect is authorized and adds necessary context.
3. Keep every issue generic: no customer or customer-of-customer names, ever.
   Group related findings into one checklist issue per area. Include concrete,
   testable `## Acceptance criteria`. No speculative hardening, ideas or
   "investigate later" issues. If filing is outside the request, list necessary
   follow-ups in the report instead of creating them.
4. **Close what is done**, through the correct delivery mechanism below. Partial
   delivery stays open with exactly what remains. Do not manufacture completion
   or create extra issues merely to move unfinished scope elsewhere.
5. Prefer bounded issues that can be finished completely over starting large
   epics. Report completed dispositions, not how many new issues were produced.

## Close with a reason, through the owning mechanism

For issue references in the PR body, use `cratis-platform-prepare-release-pr`.
Before changing disposition, confirm the actual PR state, release
intent and repository workflow; a merged PR is not proof of a published release.

- **Release-action delivery:** for a fully delivered issue, the delivering
  release-note bullet ends with `(#n)`. Verify the workflow enables issue closing and grants `issues: write`. When
  those prerequisites hold, the action closes it at release; do not close it by
  hand. If either is missing, report the gap rather than claiming automation
  will close it. If release is pending, keep that dependency visible.
- **Manual completion:** only for a `no-release` PR or a repository without
  release-action, and only when the request includes closing. Confirm all scope
  is delivered and no required PR is open, unmerged, reverted or failing. Set
  Done in a new closing comment and close with reason `completed` and a public
  delivery link.
- **Duplicate or obsolete:** close only with clear evidence and authority. Mark
  a duplicate using `--duplicate-of` and the canonical issue number or public
  URL. For obsolete work, use `--reason "not planned"` and link what superseded
  it in the closing comment. If uncertain, leave it open and report why.
- **Partial or unauthorized disposition:** leave it open with truthful remaining
  scope or report the proposed disposition. Do not invent follow-up authority.

For an authorized manual completion, for example:

```bash
gh issue close <n> --repo OWNER/REPO --reason completed \
  --comment "Delivered in <public PR URL>. The agreed behavior is available."
```

No closing keywords are needed in the PR description.

## End-of-work audit

List issues touched by this work and reconcile each against its PR and release.
For example, `gh issue list --repo OWNER/REPO --assignee @me --state open` helps
find assigned work, but does not replace the list of issues actually touched.
Check merged PRs for completed work still open; distinguish pending release-action
closure from an authorized manual disposition. Verify closure through the issue's
actual state, not an assumption about merging.

Leave no issue appearing actively worked without an active writer. For unfinished
work, post an authorized new Paused or Blocked comment with what remains and what
it waits for; leave any legacy body status untouched. Reconcile follow-ups
with existing issues. Perform only authorized mutations; otherwise report the
proposed changes and the blocker. Summarize completed issues, pending release
closures and unfinished scope without publishing local paths or harness details.

## How it is proven

Read the final title, body, comments and state, for example with
`gh issue view <n> --repo OWNER/REPO --json title,body,comments,state`. The title,
description and pre-existing comments are unchanged; new comments match the
actual PR and release, and any authorized closure is observable. Until
release-action runs, pending closure is not Done.

## What breaks

- Editing existing issue text loses traceability and risks concurrent overwrites.
- Routine progress comments needlessly notify subscribers; meaningful events do not.
- Manual closure before release bypasses release-action's delivery contract.
- Filing every advisory grows the backlog without a necessary delivery.
- Stopping without a paused or blocked event leaves readers expecting active work.
