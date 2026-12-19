<!-- cratis-ai-managed: skills/cratis-engineering-post-mortem/references/public-safe-wording.md -->
# Public-safe wording

Treat the post-mortem, issue drafts and filing log as public. Before filing,
scan the review and every issue title, body and link destination. Before
returning or publishing, rescan the updated review and filing log, including
any destinations just added. See Public-safe pass in the skill for the full
list of replacements.

## Before and after

| Before | After |
|---|---|
| Alex approved it without review | The change was merged without review |
| Failed on db-07.corp.example | Failed on `<database-cluster>` |
| Read from a local home directory path | Read from `<local-config>` |
| Connection string pasted from the log | `<redacted: connection string>` |
| The vendor's bug broke our upload | Uploads failed after the tool upgrade; the cause is Unverified |
| Owner cell with a personal handle | The release owner (assignment confirmed in the authorized tracker) |
| Generic link label pointing to an internal run | `<run-link>` with no link destination |

## Scan checklist

Check the text and the actual target of every link, not just its label.
Check URL paths, query strings and fragments for private identifiers or
credentials. Share a stable public link only when the whole destination is safe;
otherwise use plain placeholder text. Keep personal ownership only in the
authorized tracker, not the review, issue prose or filing log.

- Local path prefixes for user home directories.
- Personal names, handles and email addresses, including in Owner cells.
- The words `token`, `key`, `password`, `secret`, `bearer`.
- IPv4 addresses and internal hostname suffixes.
- Long hexadecimal strings, which are often commit or key material.
- Private tracker identifiers, repository names and issue titles, including
  in the filing log.

End the review with a **Redaction note** naming the categories removed,
never the values. If material cannot be made safe for the destination, do not
file or share it.
