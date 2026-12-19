<!-- cratis-ai-managed: skills/cratis-engineering-issue-design-note/references/design-note-format.md -->
# Design comment templates and provenance checks

## Contents

- Design and revision comment
- Selection, withdrawal and approval comments
- Who wrote and edited a comment

`OWNER/REPO`, issue `123`, the commit, the comment IDs, the paths and the
prose below are illustrative.

## Design and revision comment

Draft in the ignored `.ai-work` folder. Only the authorized owning session
posts, using `--body-file` to create a new self-contained comment. Leave the
issue and existing comments untouched, including your own earlier notes.

````markdown
Supersedes: https://github.com/OWNER/REPO/issues/123#issuecomment-1111111111

```json
{
  "schema": "issue-design/v1",
  "repo": "OWNER/REPO",
  "issue": 123,
  "target": "main",
  "base": "0123456789abcdef0123456789abcdef01234567",
  "rev": 2,
  "status": "proposed",
  "risk": "ordinary",
  "supersededBy": null
}
```

## Problem and root cause
Invoice totals ignore discounts because the calculation reads the list price
(https://github.com/OWNER/REPO/blob/0123456789abcdef0123456789abcdef01234567/<path>#L40-L52).

## Approach
## Steps
## Files and dependencies
## Public API and compatibility
## Performance
## Specs to add
## Gate
## Done when
## Risks and open questions
## Out of scope
````

- Omit `Supersedes` on rev 1. For a revision, put one `Supersedes` line outside
  quotes and code, naming the exact URL of the note it replaces. The revision
  is complete on its own and leaves the earlier note unchanged.
- Pin every code link to `base` with a commit permalink, never a branch link.
- In **Gate**, give commands CI can run as written: no local paths or
  harness-only wrappers.
- In **Risks and open questions**, prefix each blocker with `BLOCKING`.

## Selection, withdrawal and approval comments

State the action explicitly along with the exact design comment URL and `rev`.
Use a plain statement, not a link in discussion, a question, a quote or an
example. Selection and withdrawal come from the designated issue owner;
approval comes from the approver named by the governing policy. Publish each
as a new, unedited comment; if it needs correction, post a new comment that
explicitly resolves the earlier one.

```text
Selected design: https://github.com/OWNER/REPO/issues/123#issuecomment-2222222222 (rev 2)
```

```text
Withdrawn: https://github.com/OWNER/REPO/issues/123#issuecomment-2222222222 (rev 2). The approach no longer fits the new storage layout.
```

```text
Approved: https://github.com/OWNER/REPO/issues/123#issuecomment-2222222222 (rev 2)
```

## Who wrote and edited a comment

`gh issue view --json comments` does not return the latest editor. Read all
pages from the issue's verified GitHub host. A partial or failed read cannot
establish a valid chain or control comment:

```sh
gh api --hostname github.com graphql --paginate \
  -f query='query($owner:String!,$repo:String!,$issue:Int!,$endCursor:String){repository(owner:$owner,name:$repo){issue(number:$issue){comments(first:100,after:$endCursor){pageInfo{hasNextPage endCursor} nodes{url createdAt author{__typename login} authorAssociation editor{__typename login} lastEditedAt body}}}}}' \
  -f owner=OWNER -f repo=REPO -F issue=123
```

For each comment you rely on:

- `author.__typename` is `User` and `authorAssociation` is `OWNER`, `MEMBER`
  or `COLLABORATOR`. A `Bot`, a missing author or any other association is not
  eligible.
- **Control comments:** verify the author is the principal authorized for the
  action, not just eligible to write. Require `editor` and `lastEditedAt` both
  to be present and `null`. Any edit or missing evidence disqualifies the
  comment; even write access cannot transfer the author's authority.
- **Designs:** both edit fields `null` means unedited. Otherwise require a
  known edit time and a `User` as latest editor. If the editor differs from
  the author, check repository permission: `admin` or `write` is eligible;
  any other value or a failed call means stop. Any edit invalidates earlier
  review and any earlier approval; use `lastEditedAt` on the design and
  `createdAt` on the unedited approval to establish order.

  ```sh
  gh api --hostname github.com repos/OWNER/REPO/collaborators/<editor-login>/permission --jq .permission
  ```
- Inspect `body` for an explicit `Supersedes` line or control action; the exact
  design comment URL appearing in prose is not itself a link in the chain or
  evidence of a control action.
