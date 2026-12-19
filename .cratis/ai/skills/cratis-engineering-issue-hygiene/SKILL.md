---
name: cratis-engineering-issue-hygiene
description: Use when starting issue-linked work, claiming an issue, posting a meaningful issue event, filing a follow-up or closing an issue. Not for recording an implementation design in an issue comment (use cratis-engineering-issue-design-note).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-engineering-issue-hygiene/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Leave fewer issues, with a truthful timeline

## Contents

- How an issue works here
- When to use this skill
- Default path
- Capability catalog
- Public text
- Done when
- What breaks

## How an issue works here

An issue is a public timeline that must make sense to a reader outside the session.

- **Text is append-only.** Never edit an issue's title, description or any existing comment, including the agent's own comments, and never delete a comment. Correct or supersede with a new comment that links the earlier one. Leave legacy status blocks in issue bodies untouched; do not create, refresh or remove one. Editing loses traceability and can overwrite a concurrent writer.
- **Metadata is not text.** Labels, assignees, milestones, relationships and opening or closing issues remain allowed when authorized. PR descriptions stay editable: they are the release notes.
- **One writer.** One person or session owns public comments and disposition for a named issue. Delegated workers report findings to that owner and never claim or mutate the issue. An explicit handoff transfers the issue, and the previous writer stops publishing to it. If another writer is active, coordinate rather than publish in parallel.
- **The request is the authority.** A request to work on an issue authorizes the claim only, not comments, labels, filing or closure. A request such as "update these issues" authorizes what those words ordinarily entail (the `operational-safety` rule). Tool access or a passing check adds no authority.
- **Comments can notify subscribers.** Post only meaningful events.
- **A closed issue carries a reason**: `completed`, `not planned` or `duplicate`. The reason is part of the public record.
- **Issue closure has an owner.** `cratis/release-action` can close issues when it creates a GitHub release, before required artifacts ship. A repository may instead own closure at default-branch merge. Neither a merge nor a closed issue proves publication. See [issue disposition](references/issue-disposition.md) for the notes the action scans and the evidence required before calling work Done.

## When to use this skill

Use it when issue-linked work starts, at each public event, before filing a follow-up and before any disposition. Hand off for:

- An implementation design or a changed decision posted to the issue: `cratis-engineering-issue-design-note`. It is still a new comment under these rules; there is no design-note exception.
- The PR description and the exact form of its issue references: `cratis-commits-and-pull-requests`.
- Claims with leases across parallel lanes: `cratis-orchestration-lanes`.
- Continuing work another person or session started: `cratis-engineering-inherited-work`.
- Any issue step in a repository whose own rules declare its workflow governed by Cratis Direct: [work in Direct](../cratis-engineering-work-in-direct/SKILL.md) replaces the `gh` and remote Git steps here (reading, claiming, filing, commenting, labeling, closing). The text rules in this skill still apply.

No application SDK is involved; use the same Git and `gh` workflow regardless of the project's language.

## Default path

Examples use illustrative names and placeholders.

1. **Identify the issue.** This applies when the user, branch, task or handover names an issue number in a known repository. No known repository or issue means no guessed assignment and no issue writes. Done: you can state `OWNER/REPO#<n>`.
2. **Read it** with `gh issue view <n> --repo OWNER/REPO --comments`: description, comments, assignees, state and any status block. Done: you can say what is asked, what is decided and who owns it.
3. **Claim it once, before the first edit.** Read `gh issue view <n> --repo OWNER/REPO --json assignees,state`.
   - Open and unassigned: `gh issue edit <n> --repo OWNER/REPO --add-assignee @me`. `@me` means the authenticated user, not an invented identity.
   - Already assigned: never replace or add to an existing assignment.
   - Closed: say so; do not reopen or assign it.
   - Assignment fails (permissions or authentication): report it and continue with the work.

   Done: `assignees` lists you, or you have reported why not. Do not repeat the claim on every turn.
4. **Work without growing the backlog.** Fix a small finding in the same files and risk area as the change; fix review advisories cheaply inline or drop them. File only as [issue disposition](references/issue-disposition.md) allows.
5. **When authorized and ready to open the PR, assign it to yourself.** Use the already-pushed, verified head (see Claim and assign) and follow `cratis-commits-and-pull-requests` for release intent. In a release-action repository, end the delivering bullet with `(#n)` only for full, authorized closure; write `(part of #n)` for partial delivery. Post the PR-opened event only when authorized. Done: `gh pr view <pr> --repo OWNER/REPO --json assignees,body` shows you and the intended reference.
6. **Re-read before every key step**: starting, changing scope, updating public state, filing follow-ups, merging or disposing of the issue, with `gh issue view <n> --repo OWNER/REPO --comments` and `gh pr view <pr> --repo OWNER/REPO`. Do not act on an old summary after drift.
7. **Let the owning mechanism close the issue, then audit.** Use [issue disposition](references/issue-disposition.md) before any closure, follow-up or end-of-work audit. Done: you verified the actual `state` and `stateReason`, accounted for unfinished scope, and separately verified delivery or reported publication as pending or blocked.

## Capability catalog

Reading needs no authority. Every write below needs a request that names its effect.

### Read and verify

| What | Command | When |
| --- | --- | --- |
| Issue and timeline | `gh issue view <n> --repo OWNER/REPO --comments` | Before every key step |
| Claim check | `gh issue view <n> --repo OWNER/REPO --json assignees,state` | Before claiming |
| Final record | `gh issue view <n> --repo OWNER/REPO --json title,body,comments,state,stateReason` | After a mutation and at the end of work |
| PR delivery | `gh pr view <pr> --repo OWNER/REPO --json state,mergedAt,mergeCommit,labels,body,closingIssuesReferences` | Before disposition: identify the merge, release intent and possible merge-owned closure |
| Candidate release | `gh release list --repo OWNER/REPO`, then `gh release view <tag> --repo OWNER/REPO --json tagName,isDraft,isPrerelease,publishedAt,body` | Find the actual stable release and its notes, not just the latest release |
| Containing tag | `git merge-base --is-ancestor <merge-sha> <tag>^{commit}` with the tag verified against the correct remote | Exit zero confirms containment, not that required artifacts shipped or the change is still present |
| Release-action in use | Check the effective release workflow and its run: triggers, release inputs, `close-resolved-issues` and whether the token can write issues (`issues: write` for the workflow token) | Before relying on automatic closure |
| Duplicates in the repository | `gh issue list --repo OWNER/REPO --state all --search "<terms> in:title,body"` | Before filing |
| Duplicates across the organization | `gh search issues "<terms>" --owner <org>` | When the finding may belong to another repository |
| More results | `--limit <count>` on list/search | When the first page is insufficient; `gh search issues` accepts at most 1,000. Narrow broad searches by repository or date, vary terms, and inspect plausible matches; a capped or incomplete result does not rule out duplicates |
| Your open assignments | `gh issue list --repo OWNER/REPO --assignee @me` | End-of-work audit aid; never a substitute for the issues actually touched |

### Claim and assign

| What | Command | When |
| --- | --- | --- |
| Claim the issue | `gh issue edit <n> --repo OWNER/REPO --add-assignee @me` | Open and unassigned only, once at the start |
| Open and assign your PR | Add `--head <pushed-head> --assignee @me` to `gh pr create` | Only after publication is authorized and the remote head is verified. `--head` skips CLI pushing and forking; without it creation can push or offer to fork, and even `--dry-run` may push |
| Assign an existing PR | `gh pr edit <pr> --repo OWNER/REPO --add-assignee @me` | If a PR you opened was not assigned to you |
| Release your own claim | `gh issue edit <n> --repo OWNER/REPO --remove-assignee @me` | Only when the user asks or an explicit handoff transfers the issue; never remove another person |

### Append an event

Post with `gh issue comment <n> --repo OWNER/REPO --body-file "$draft"`, where `$draft` is in the ignored `.ai-work` folder. Use `--attach <file>` only for an authorized, necessary image or video; use `--attach '<file>#<alt text>'` for an image when alt text is not already in the draft. Before attaching, scan the export directory with `gitleaks dir <dir>` (or the repository equivalent), redact all findings, and check the actual media for customer details and secrets the scanner cannot see (`local-work-artifacts`). On any failure, use [attachment recovery](references/issue-disposition.md) before retrying.

Post a new, self-contained comment only at an event a reader needs:

- **Started or claimed:** optional and minimal; prefer assignment instead.
- **Pull request opened:** link the public PR and state what it delivers.
- **Blocked or paused:** explain the reason, what remains and what must happen before work can resume.
- **Done or closing:** state what shipped, link the delivery and name any necessary follow-ups. Pending release is not Done. A release-action closure posts its own comment; do not add one.
- **Correction:** a new comment that links the comment it corrects.
- **Design decision, or a changed decision superseding an earlier one by link:** use `cratis-engineering-issue-design-note` for the format and trust checks.

For example, a PR-opened event:

```markdown
Pull request opened: https://github.com/OWNER/REPO/pull/<pr>

It adds a retry limit to webhook delivery. The change has not shipped yet.
```

Do not post routine progress, repeated status, tool output, test counts, receipts or model and session chatter.

### File a follow-up

| What | Command | When |
| --- | --- | --- |
| New issue | `gh issue create --repo OWNER/REPO --title "<title>" --body-file "$draft"` | Necessary, authorized and no existing issue matches; draft the body from the matching template in the repository's `.github/ISSUE_TEMPLATE/` and end it with concrete, testable `## Acceptance criteria` |
| Initial metadata | `--label <name>`, `--milestone <name>`, `--assignee <login>`, `--type <name>` on `gh issue create` | Only when requested and allowed by the repository's taxonomy; where release-intent labels are PR-only, never put them on an issue |
| Initial project | `--project <title>` on `gh issue create` | Only when requested and the credential has project access (see Change metadata) |
| Initial attachment | `--attach <file>` on `gh issue create` | Only for necessary, authorized, scanned and redacted media; use the same preflight and recovery as for a comment |
| Initial relationships | `--parent <n>`, `--blocked-by <n>`, `--blocking <n>` on `gh issue create` | The follow-up belongs under an existing parent or has a real dependency |

### Change metadata

All on `gh issue edit <n> --repo OWNER/REPO`, and only when the request names the effect:

| What | Flags | When |
| --- | --- | --- |
| Labels | `--add-label <name>`, `--remove-label <name>` | Triage using the repository's issue taxonomy; keep PR-only release intent off issues (as in Chronicle) |
| Milestone | `--milestone <name>`, `--remove-milestone` | Planning the request asks for |
| Hierarchy | `--parent <n>`, `--remove-parent`, `--add-sub-issue <n>`, `--remove-sub-issue <n>` | Grouping bounded issues under an existing parent |
| Dependency | `--add-blocked-by <n>`, `--remove-blocked-by <n>`, `--add-blocking <n>`, `--remove-blocking <n>` | Recording a real dependency; explain the blocker in a new comment only when commenting is also authorized |
| Issue type | `--type <name>`, `--remove-type` | The repository uses issue types |
| Project membership | `--add-project <title>`, `--remove-project <title>` | Requires access to the project; for a scoped `gh` login the token needs `project`. If missing, report it; `gh auth refresh -s project` changes the login's permissions and needs separate authorization |

### Close or reopen

| What | Mechanism | When |
| --- | --- | --- |
| Release-action delivery (default) | `(#n)` at the end of the delivering PR bullet, one per issue; never close by hand | Fully delivered, in a repository where release-action closes issues |
| Keep open across a PR | `(part of #n)` for partial delivery or `see #n` for a related issue | Do not put a real closing marker in an aside or example anywhere in the notes or PR description |
| Merge-owned closure | The repository's configured GitHub closing link or keyword | Only where the repository owns closure at default-branch merge and that effect is authorized; never substitute it for release-action |
| Manual completion | `gh issue close <n> --repo OWNER/REPO --reason completed --comment "<what shipped and its public link>"` | Only with authorization after [delivery audit](references/issue-disposition.md) confirms full delivery and no owning closer is still pending |
| Duplicate | `gh issue close <n> --repo OWNER/REPO --duplicate-of <canonical number or URL>` | Clear evidence and authority |
| Obsolete | `gh issue close <n> --repo OWNER/REPO --reason "not planned" --comment "<why, and the superseding public link>"` | Clear evidence and authority |
| Reopen | `gh issue reopen <n> --repo OWNER/REPO --comment "<why>"` | Only when the request asks, such as a closure shown to be wrong; never to claim a closed issue |
| Transfer | `gh issue transfer <n> OWNER/OTHER-REPO --repo OWNER/REPO` | Only for an authorized move of an open issue between eligible same-owner repositories, with at least moderate access to both; never private to public. Verify the new URL and retained metadata at the destination |

### Never

- `gh issue edit` with `--title`, `--body`, `--body-file` or `--attach` (which appends to the description) on an existing issue, or the same edits in the web interface.
- `gh issue delete`: it erases the whole timeline; close with a reason instead.
- `gh issue comment` with `--edit-last` or `--delete-last`, or editing or deleting any comment.
- Closing by hand while the owning closer or publication is pending.
- Introducing GitHub closing links or keywords (such as `Closes #n`) in a release-action repository; they can close at default-branch merge, including keywords in commit messages.
- Locking or unlocking conversations, pinning or unpinning, managing linked branches, or managing issue artifacts: separate operations, not ordinary issue hygiene and not implied by an issue-work request.

## Public text

- Each comment stands alone: what happened, why it matters, what comes next.
- Use absolute public URLs. Summarize a local plan; never link its file path.
- Do not put local paths, harness commands, credentials or private context in public issue or PR text.
- Never name a customer or a customer's customer in an issue, comment or PR. Describe the situation generically ("a large enterprise tenant") and strip identifying products, systems and people.
- Keep secrets out of output and save any private comment draft in the ignored scratch folder.
- After posting, read `gh issue view <n> --repo OWNER/REPO --comments`. The new comment says what was intended and existing issue text stays intact.

## Done when

- `gh issue view <n> --repo OWNER/REPO --json title,body,comments,state,stateReason` shows the title, description and pre-existing comments unchanged.
- New comments match the actual PR and release.
- Any authorized closure is observable with the right reason. Where publication is required, the containing stable tag and required artifacts are verified before calling the work Done, even if the issue already closed.
- No issue you touched appears actively worked without an active writer: unfinished work has an authorized Paused or Blocked event, or the proposed event is in your report.

## What breaks

- Editing existing issue text loses traceability and risks concurrent overwrites.
- Routine progress comments create notifications without a useful event.
- Manual closure before delivery bypasses the owning mechanism and misstates what shipped.
- Trailing bullet markers are the writing convention, not a parser boundary. A marker in a sentence or indented example can still close an issue if that text reaches the scanned notes.
- Inspecting only the PR or latest release misses pending batches, explicit release notes, closure failures and downstream publication failures.
- Filing every advisory grows the backlog without a necessary delivery.
- Stopping without a paused or blocked event leaves readers expecting active work.
