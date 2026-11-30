---
name: cratis-engineering-issue-hygiene
description: Use when claiming an issue, posting a meaningful issue event or deciding an authorized disposition. Not for recording a design comment (use cratis-engineering-issue-design-note).
license: LICENSE
compatibility: Requires git and the GitHub CLI (gh).
---
<!-- cratis-ai-managed: skills/cratis-engineering-issue-hygiene/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Leave fewer issues, with a truthful timeline

An issue must make sense to a reader outside the session. Issues are append-only:
never edit an issue's title, description or any existing comment, including the
agent's own comments. Leave legacy status blocks in issue bodies untouched.
Labels, assignees, milestones and opening or closing issues remain allowed when
authorized. PR descriptions stay editable: they are the release notes.

The request authorizes its named effects, not arbitrary filing or closing.

## One writer and a clear claim

One person or session owns public comments and disposition for a named issue.
Delegated workers report findings to that owner. An explicit handoff can transfer
the named issue, but the previous writer must stop publishing to it. Append-only
comments preserve traceability and avoid concurrent overwrites of issue text.

Before starting, read the issue, comments, assignees and any status block. Follow this claiming procedure and the `issue-assignment` rule where installed
with `cratis/engineering`:

- Applies when the user, branch, task or handover names an issue number in a
  known repository. No known repository or issue means no guessed assignment.
- Read assignees and state in that issue's repository:
  `gh issue view <n> --repo <owner>/<repo> --json assignees,state`.
- If open and unassigned, run
  `gh issue edit <n> --repo <owner>/<repo> --add-assignee @me`.
  `@me` means the authenticated user, not an invented identity.
- Never replace or add to an existing assignment. Skip a closed issue; say so
  without reopening or assigning it.
- Do this once, at the start before the first edit, not on every turn. If it
  fails (permissions or authentication), report it and continue with the work.

Assign each PR you open the same way: `gh pr create --assignee @me`, or
`gh pr edit <n> --add-assignee @me` afterwards.

The request to work on the issue authorizes this assignment only, not comments,
labels or closure. If another writer is active, coordinate rather than starting
parallel publication. Delegated workers do not claim or mutate the issue.

## Append meaningful events, not progress chatter

When comments are authorized, post a NEW self-contained comment only at an event
a reader needs:

- **Started or claimed:** optional and minimal; prefer assignment instead.
- **Pull request opened:** link the public PR and state what it delivers.
- **Blocked or paused:** explain the reason, what remains and what must happen
  before work can resume.
- **Done or closing:** state what shipped, link the delivery and name any
  necessary follow-ups. Pending release is not Done.

Each comment stands alone: what happened, why it matters, what comes next.
Correct outdated information with a new comment linking the earlier one, never
by editing it. A design decision is a new comment; a changed decision is a new
comment superseding the earlier one by link. There is no design-note exception;
read **cratis-engineering-issue-design-note** for that format and trust checks.
Do not post routine progress, repeated status, tool output, test counts, receipts
or model/session chatter. Do not create, refresh or remove a status block.

Use absolute public URLs. Summarize a local plan; never link its file path.
Do not put local paths, harness commands, credentials or private context in
public issue or PR text. Never name a customer or a customer's customer in an
issue, comment or PR; describe the situation generically ("a large enterprise
tenant") and strip identifying products, systems and people. Keep secrets out
of output and save any private comment draft in the ignored scratch folder. For
an authorized PR-opened event, set `draft` to the comment file's path, then:

```bash
gh issue comment <n> --repo OWNER/REPO --body-file "$draft"
gh issue view <n> --repo OWNER/REPO --comments
```

Verify the new comment says what was intended; existing issue text stays intact.

Re-read the issue and PR before every key step: starting, changing scope,
updating public state, filing follow-ups, merging or disposing of the issue.
For example, use `gh issue view <n> --repo OWNER/REPO --comments` and
`gh pr view <pr> --repo OWNER/REPO`. Do not act on an old summary after drift.

Read [issue disposition](references/issue-disposition.md) when considering a follow-up, closing an issue, or performing the end-of-work audit.
