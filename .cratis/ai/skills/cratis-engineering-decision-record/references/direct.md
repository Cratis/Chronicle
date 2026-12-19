<!-- cratis-ai-managed: skills/cratis-engineering-decision-record/references/direct.md -->
# Decision records in Cratis Direct

## Contents

- Consult
- Submit, correct or revise
- Retry keys
- REST
- Worker callback

## Consult

Use the Direct MCP tools in the skill's capability catalog in an interactive
session. Use REST for an HTTP integration and the callback URL for a Direct
worker. All three consult or propose; none can revise or give a verdict.

- Prefer `direct_decisions_in_force` to the index. The result supplies `items`,
  `total`, `nextCursor`, `complete` and `note`. Keep reading with the same filters
  until complete. For example, to check both `Exports/Delivery` and
  `Exports/Storage`, query each path under `example/reporting` and deduplicate by
  record id, or omit the path and check the broader result yourself.
- `direct://knowledge/decisions` supplies `items` and `note`. Each item has `id`,
  `number`, `title`, `status`, `class`, `reversibility`, `scope`, `replacedBy` and
  `uri`. Read that URI or use the full record read; index metadata does not tell
  you what to obey. Both resources require `direct:read`.
- A full record includes `id`, `number`, `title`, `status`, `class`,
  `reversibility`, `scope`, `body`, `supersedes`, `supersededBy`, `returnReason`,
  `proposedBy`, `decidedBy`, `revision` and `uri`. Replacement links on the full
  record are identities; resolve them with the same full-record read.
- Read `scope.product` as a product id (null means unrestricted) and
  `scope.repositories` as entries with `repository` and `paths`. An empty
  repository list means unrestricted; an empty `paths` list means all paths in
  that repository. In Direct globs, `*` stays in one path segment, `?` matches one
  non-slash character, `**` crosses segments and `**/` can match no directories.

## Submit, correct or revise

- **`returned` with no `id` or `number`:** nothing was recorded. Fill the fields
  listed in `missing` and submit the corrected proposal with a new retry key.
  The required text is the title, context, decision, options considered,
  default if unanswered, and timeline and scope. Verification and consequences
  are optional to the API, not substitutes for any required section.
- **`proposed` or `unchanged` with an `id`:** a proposal exists. The response is
  not a verdict or necessarily its current state; read it back by id. Give the
  human its number or id and point them to the Direct Inbox if it is waiting.
  Keep working only within the decisions in force; report the pending choice.
- **A full record with `status: returned`:** a human sent an existing record
  back. Read `returnReason`. Only the original proposer may revise this record
  while it is open (`proposed` or `returned`); revision puts a returned record
  back in `proposed` under the same id. If all you have is MCP, REST or the
  worker callback, report the return reason and hand revision back to the
  proposer; these interfaces cannot revise. Do not create a duplicate.
- **A full record with `status: accepted`:** follow its scope. When accepting a
  successor, Direct supersedes the whole predecessor, so confirm the successor
  carries every still-binding term and scope. Read back both records and their
  links before reporting a completed replacement. If the predecessor has
  already been superseded by something else, revisit the choice against the
  records now in force rather than assuming the pending successor can bind.

## Retry keys

Use a non-secret `idempotencyKey` in MCP or `Idempotency-Key` on HTTP POST.
A key is 1–200 ASCII letters, digits, `.`, `_`, `:` or `-`. Give each intended
change a new key. On a timeout or transient error, retry as the same caller
with the same key and identical input to avoid creating a duplicate. A replay
can return the first result, not the current record status. Changed input under
the same key is refused; even a correction after an incomplete submission
requires a new key. Do not use a new key merely because the first reply was lost.

## REST

Use the signed-in integration's authorized access: `direct:read` for GET and
`direct:write` for POST. The POST is made as the verified member.

- `GET /v1/decisions` — accepts `product`, `repository`, `path`, `cursor` and
  `limit` as query parameters, with the same conditions as the MCP list.
- GET the same path with `/{record}` appended — accepts the record number or identity.
- `POST /v1/decisions` — accepts the proposal JSON below and the retry header.
  Machine failures are HTTP problem responses; a complete call that reports
  missing proposal text can instead return `status: returned` with no id.

```json
{
  "title": "Retry export delivery for one hour",
  "class": "contract",
  "reversibility": "costly",
  "repositories": ["example/reporting:Exports/Delivery/**"],
  "body": {
    "context": "Receivers sometimes restart during scheduled maintenance.",
    "decision": "Retry failed deliveries for one hour.",
    "optionsConsidered": "Retrying for a full day risks duplicate processing after reconciliation.",
    "defaultIfUnanswered": "Keep failing immediately; operators must replay missed deliveries.",
    "timelineAndScope": "From the next delivery rollout; excludes manual exports.",
    "verification": "Done when an outage recovers within the window. Verify by testing a receiver restart."
  },
  "source": {"harness": "pi", "session": "export-review"}
}
```

The HTTP shape uses `class` for MCP `kind`, `body.decision` for `choice`, the
other text under `body` (including optional `consequences`), and `source.harness`
and `source.session` for provenance. Optional top-level `product`, `repositories`
and `replaces` use the same scope and replacement semantics as MCP.

## Worker callback

Use `DIRECT_DECISIONS_URL` and the header `Authorization: Bearer` with the
`DIRECT_CALLBACK_TOKEN` value. Never expose the token in provenance or output.
These are authenticated HTTP callbacks, not MCP tools. Reads reach
organization-wide records and records for products that own repositories of
issues the work covers; a proposal is recorded as the agent doing the work.

- `GET` the base URL with `repository`, `path`, `cursor` and `limit`; there is
  no `product` query. The same pagination and path conditions apply.
- `GET` the base URL plus `/{record}` to read a reachable record in full.
- `POST` the base URL with the REST JSON and retry header. If specifying
  `product`, supply the reachable product's id, not its name. If specifying
  `replaces`, name an accepted predecessor reachable from the work.
