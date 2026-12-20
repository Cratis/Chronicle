<!-- cratis-ai-managed: skills/cratis-session-handoff/references/handoff-template.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Handoff template

## Contents

- Template
- Filled example

## Template

Use this shape for `STATE.md`, `handoff.md` and a lane's `handoff-<lane-id>.md`.
Copy the headings and table header rows exactly and keep them in this order;
every section stays present, holding `none` when empty. Fill each part by the
skill's template parts and field values. Redact sensitive values before writing,
even in quotes. Record actions and commands as proposals, not permissions.

```markdown
# Handoff: <task>

**Preconditions:** repository `<owner>/<name>`, branch `<branch>`, HEAD `<full-sha>`,
worktrees `<absolute paths>`, written `<date>`.

## Goal
<one sentence>

## Repositories and worktrees
| Path | Repository | Branch | HEAD (full SHA) | State | Ahead/behind |
|---|---|---|---|---|---|
| <absolute path> | <owner>/<name> | <branch or (detached)> | <full-sha> | <clean or dirty> | <ahead>/<behind>, no upstream or unknown |

## Verified facts (with evidence)
- <fact>: <evidence: command run, SHA, run id>

## Plans and hypotheses (not verified)
- <plan or guess>

## Watch and action
| Id | Target (immutable) | Action on completion | How to cancel |
|---|---|---|---|
| <watch id> | <CI: host/owner/repo, run ID, attempt, head SHA; PR: base host/owner/repo, number, head SHA; otherwise exact job or subagent ID> | <proposed action> | <proposed step or none> |

## Finished, results not yet read
- <job id>: <where the result lives>

## Open questions carried forward
- <question>: <who asked and when>, <status>

## User directives (verbatim)
- D1 — <active, or retired; replaced by D2>; source: <session/message, date or link>
> <the user's own words, exact except for [REDACTED] spans>

## Agent decisions (with reasons)
- <agent decision>; reason: <why>

## Next commands
1. <Verify every checkout, then review active directives before any watch action.>
2. <Proposed command for the verified target, if still authorized.>

## Files to read
- `<absolute path>`
```

## Filled example

Names, paths and values here are illustrative. The task spans two worktrees, so
the note lives in the main checkout's `.ai-work` folder. Here `<notes>` abbreviates
the absolute path of the task's folder, `export-retry` inside
`/src/export-service/.ai-work`; a real handoff writes that absolute path out in
full.

```markdown
# Handoff: export retry cap

**Preconditions:** repository `example-org/export-service`, branch `export-retry`,
HEAD `0123456789abcdef0123456789abcdef01234567`, worktrees
`/src/.worktrees/export-retry` and `/src/.worktrees/export-docs-retry`, written
2025-01-01.

## Goal
Cap export retries at five and surface the final failure.

## Repositories and worktrees
| Path | Repository | Branch | HEAD (full SHA) | State | Ahead/behind |
|---|---|---|---|---|---|
| /src/.worktrees/export-retry | example-org/export-service | export-retry | 0123456789abcdef0123456789abcdef01234567 | clean | 2/0 |
| /src/.worktrees/export-docs-retry | example-org/export-docs | export-retry-docs | 89abcdef0123456789abcdef0123456789abcdef | dirty | no upstream |

## Verified facts (with evidence)
- Cap and spec committed: `git log -1` shows the SHA above.
- Export specs pass: the repository's spec command exited 0 at that SHA.
- Pull request 47 is open at the recorded head: `gh pr view 47 --repo github.com/example-org/export-service --json headRefOid,state` shows the full SHA above and `OPEN`.

## Plans and hypotheses (not verified)
- The integration job may need the same cap; not inspected.

## Watch and action
| Id | Target (immutable) | Action on completion | How to cancel |
|---|---|---|---|
| ci-1 | `github.com/example-org/export-service`, run `1234567890`, attempt `2`, head `0123456789abcdef0123456789abcdef01234567` | If still authorized: on failure, inspect that attempt's failing job log and report the cause; on success, report the check passed | none |

## Finished, results not yet read
- review-1: findings are in `<notes>/review-1.md`

## Open questions carried forward
- Should the cap be configurable per tenant: asked by the user in the first session, unanswered.

## User directives (verbatim)
- D1 — active; source: user message at the start of the first session.
> Do not change the public job interface.

- D2 — retired; replaced by D3; source: user message after the first session's review.
> Cap export retries at three.

- D3 — active; source: user message at the start of the second session.
> Cap export retries at five.

## Agent decisions (with reasons)
- Keep the cap local to the export job; reason: other retry paths are outside the task.

## Next commands
1. Verify both checkout rows with the skill's Git checks, including `git -C <path> status --porcelain=v2 --branch --untracked-files=normal` for each path.
2. Re-read the active directives and review the unread result.
3. `gh run view 1234567890 --repo github.com/example-org/export-service --attempt 2 --json attempt,headSha,status,conclusion`; compare `attempt` and `headSha` with `ci-1` before using the outcome.

## Files to read
- `<notes>/STATE.md`
- `<notes>/review-1.md`
```
