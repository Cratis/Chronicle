<!-- cratis-ai-managed: skills/cratis-engineering-issue-design-note/references/design-note-format.md -->
# Design comment format and drift check

## Format

Post each design as a new self-contained comment. Never edit the issue's title,
description or any existing comment, including the agent's own design notes;
follow **cratis-engineering-issue-hygiene**. Leave legacy status blocks untouched.
A changed decision is a new complete design comment with rev N+1 and an absolute
`Supersedes: <earlier design comment URL>` link. The earlier comment stays intact.
The comment holds exactly one fenced `json` block, the single source of truth.
Do not repeat base, revision or status in the markdown.

```json
{
  "schema": "issue-design/v1",
  "repo": "OWNER/REPO",
  "issue": 123,
  "target": "main",
  "base": "0123456789abcdef0123456789abcdef01234567",
  "rev": 1,
  "status": "proposed",
  "risk": "ordinary",
  "supersededBy": null
}
```

Validate every field; any failure, an unknown key, a second block or invalid
JSON makes the design **not usable**:
- `schema` is exactly `issue-design/v1`; `repo` and `issue` equal the current
  issue; `target` is a non-empty valid branch name (`git check-ref-format`).
- `rev` is an integer >= 1; `base` is a full 40-hex commit.
- `status` is `proposed`, `accepted`, `superseded` or `withdrawn`; `risk` is
  `ordinary` or `high` (high: major or breaking change, public API, migration,
  security or permissions, CI or secrets, product choices).
- `supersededBy` is a URL only when `status` is `superseded`, otherwise null.
  This forward link supports legacy notes; new revisions leave it null and use
  the backward `Supersedes` link without editing the earlier note.

Sections, in order: Problem and root cause (permalinks pinned to `base`),
Approach, Steps, Files and dependencies, Public API and compatibility,
Performance, Specs to add, Gate (exact portable CI commands), Done when,
Risks and open questions (mark BLOCKING), Out of scope.

## Drift check (fail closed)

1. `git fetch origin`.
2. `git cat-file -e <base>^{commit}`.
3. `git merge-base --is-ancestor <base> origin/<target>`, and the same for the
   synced work `HEAD`.
4. List the full, unscoped `git diff --find-renames --name-status <base> origin/<target>`
   and `<base> HEAD`, plus `--stat`. Then read the content diffs
   (`git diff --find-renames <base> origin/<target> -- <paths>`) of everything
   relevant: named files and renames, dependencies and lockfiles, contracts,
   config, CI workflows. Re-read the issue and linked issues and PRs updated
   since the design.
5. Inspect dirty work explicitly: `git status`, `git diff --cached`, `git diff`
   and the relevant untracked files that `git status` lists. `HEAD` does not
   cover dirty work; if it cannot be inspected, stop.
6. Outcome before coding: any change to a design assumption, even if no named
   file was touched, means revalidate the affected steps and have the owner
   publish rev N+1. An unknown or unrelated base, missing reference, unrelated
   lineage or open BLOCKING item means stop. A material revision resets
   `status` to `proposed` and needs renewed review, plus independently
   reconfirmed task authority or approval only where applicable. No relevant
   change means record the checked target and work `HEAD` commits in the
   private brief.

There is no fast path that checks only the named files or only `--stat`.
