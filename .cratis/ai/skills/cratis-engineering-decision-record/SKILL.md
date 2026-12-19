---
name: cratis-engineering-decision-record
description: Use before a significant architectural, contract, scope or cross-cutting change, or when recording, accepting, advancing or superseding a durable decision record, in a repository's decision folder or in Cratis Direct. Not for an issue-specific implementation design (use cratis-engineering-issue-design-note).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-engineering-decision-record/SKILL.md -->

# Cratis decision records

## Contents

- What a decision record is
- When to use it, and when not
- How records behave
- Default path
- Capability catalog
- How it is proven

## What a decision record is

A decision record documents one durable choice, its scope, the alternatives
and the human verdict. Consult it before changing what it governs. Keep it in
the repository's decision set as Markdown or in Cratis Direct if Direct owns the
choice; a repository that selects `cratis/direct` has Direct own every decision,
and its decision folder is a copy Direct syncs. A handoff can summarize a decision but never holds the only copy.
Names and paths in examples are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

This workflow uses repository Markdown or the Direct interfaces below, not an application SDK.

## When to use it, and when not

Use it when:

- **You are about to make a significant architectural, contract, scope or
  cross-cutting change.** Consult the records first: an accepted record you did
  not read still binds the change. Consulting does not imply that a new record
  or human approval is required.
- **A human made a durable ruling** (in review, in chat or in a meeting) that
  later work has to obey. Record it in the same turn, while the reasoning is
  still available.
- **An accepted record no longer holds** and has to be replaced, narrowed or
  qualified.
- **Your change would contradict an accepted record.** Stop: a superseding record
  or a human verdict comes first, never a workaround.

Do not write a record for:

- **Session notes, plans, handoffs or status boards.** They are work records and
  belong in the repository's ignored local working directory.
- **An issue-specific implementation design.** Use
  `cratis-engineering-issue-design-note`.
- **Product or API documentation.** A record says what was chosen and why;
  documentation says how the thing works.
- **A work item's status.** "Blocked on X" is a work item field.
- **A reversible choice inside your own scope that nobody will re-litigate.**
  Make it and move on.
- **An implementation request or an issue's proposed plan.** The request
  authorizes ordinary in-scope work; it is not a request to create or accept a
  record. Ask only about a concrete unresolved choice whose options have
  meaningfully different consequences, in plain language, without unexplained
  labels such as "decider".
- **A decision another record set owns**, such as a company or portfolio
  decision, including one kept in Cratis Direct. Cite its id; do not copy it
  into a repository that cannot supersede it.

## How records behave

- **Only accepted choices bind, and only within scope.** Obey them whether or
  not the author read them. An accepted record overrides a corpus convention
  only if it names that convention; it never relaxes security, framework or
  API contracts, or gates.
- **Status is not implementation progress.** In Markdown, a revised `returned`
  record goes back to `proposed`; `stage` separately tracks evidence that an
  accepted choice was implemented and verified. Direct has no `stage`.
- **Acceptance is a human verdict.** Draft a proposal, never grant acceptance.
  A successor binds only after acceptance; until then the predecessor stands.
- **Preserve what people relied on.** Freeze accepted text and preserve historical
  citations. In Markdown, use a dated banner for a clarification and a new record
  for a changed choice; a partial replacement leaves the rest in force. Direct
  acceptance of a successor replaces the entire predecessor.

## Default path

1. **Discover every decision set before matching paths.** Read repository
   guidance and `.cratis/ai.json`. Include the configured `process.decisions.path`,
   any other documented sets, and check conventional locations such as root
   `decisions` and the `decisions` subfolder of `Documentation`. Consult Direct
   too when it owns decisions for the work; a missing connection is not an empty set.
2. **Read the accepted choices for every touched path.** Use each index to find
   records, then check the folder for unlisted records. Read status in front
   matter, a Markdown status line, or a status section. Match `applies-to`
   against touched paths; if absent, infer scope from the decision and its
   in/out scope. Read relevant records and follow replacement notices to verify
   the successor is accepted before treating any terms as replaced. In Direct,
   read through the last page. Report distinct matches per store; if scope or
   access is unresolved, report an incomplete consult, not zero. Stop on a
   conflict or potentially binding ambiguity and ask the owner to resolve it.
3. **Cite the records and test significance.** Use their ids on the work item,
   pull request and `Decision: <id>` commit trailer; for Direct include the number
   and `revision`. Propose only if the choice will be re-litigated, binds other
   paths, costs real rework to reverse, or rejects a reasonable alternative.
   Otherwise proceed within the records in force without proposing one.
4. **Route the proposal to the owner.** If Direct owns it (always, under `cratis/direct`), follow
   [Direct proposals and interfaces](references/direct.md): submit a proposal,
   correct any unrecorded submission, and direct the human to the **Inbox** for
   the verdict on a persisted record. Do not create a parallel Markdown record
   or use its status or stage steps. For a successor, carry forward all terms
   that must still bind, including their scope; the predecessor is replaced in full.
5. **For a repository-owned choice (never under `cratis/direct`), write the complete Markdown proposal.** Use
   [the record shapes](references/record-format.md), in the configured folder if
   set, with ids following `process.decisions.id` when configured. Include the
   rejected alternatives and why, default if unanswered and its cost, timeline,
   in/out scope, and consequences. Write `Done when` and `Verify by` before
   acceptance. Fix incomplete drafts before filing; a filed `returned` record
   goes back to `proposed` after revision. Index new proposals at `stage: none`.
6. **Record the human verdict in Markdown.** On acceptance, set `status: accepted`,
   `decided` and `decider`, and update the index. If the decider is unclear,
   explain why the choice belongs in durable documentation before asking whose
   name to record. Carry the verification criterion to the work item verbatim.
7. **Advance the Markdown stage on evidence.** Set `implemented` when the change
   is in the tree and `verified` only after observing the criterion, not just a
   green build. Update the index each time.
8. **On a Markdown replacement, link both records without rewriting the past.**
   Give the successor `supersedes` and state exactly what it replaces. After
   acceptance, branch: for a **whole** replacement, set the predecessor to
   `superseded` with `superseded-by` and update both index rows; for a **partial**
   replacement, keep it `accepted`, leave `superseded-by` unset and add a dated
   banner naming the accepted successor and the parts replaced and retained. Cite
   the successor for new work that relies on it, and cite both when relying on
   both. Do not rewrite committed trailers or another author's text; add forward
   links to open issues or pull requests only with separate authority.

Use [the decision pitfalls](references/decision-pitfalls.md) to review a consult,
proposal, verdict or replacement before reporting done.

## Capability catalog

### Front matter

| Field | When | What it holds |
| --- | --- | --- |
| `id` | Always | Stable and unique in the repository; follow the configured id convention or the folder's existing form. |
| `title` | Always | The single question the record settles, stated as the choice made. |
| `status` | Always | Review lifecycle; closed set below. |
| `stage` | Always | Implementation progress; closed set below. |
| `class` | Always | Kind of choice; closed set below. |
| `reversibility` | Always | Cost of undoing it; closed set below. |
| `applies-to` | Always | Repository-relative path globs the new record binds; check that they match the intended paths. |
| `decided` | On acceptance | Acceptance date, `YYYY-MM-DD`. |
| `decider` | On acceptance | A named person, never a role, team or tool. When that person explicitly delegated this verdict, their name stays first with the delegation noted after it. |
| `supersedes` | When replacing | Id of the record this one replaces, in whole or in part. |
| `superseded-by` | When replaced in whole | Id of the replacing record. Set together with `status: superseded`; one without the other strands the reader. |

Keep repository-local fields (a proposal date, linked issues,
documentation-site metadata) where the folder already uses them; never drop a
field above in their favor.

### Closed value sets

Write only these values in anything you author. Existing records may carry drift
(for example `Approved` for `accepted`, `easy` or `cheap` for `reversible`,
`designed` for `none`, or `amends`, `qualifies` or `supersedes-in-part` for a
partial `supersedes`); read it as the nearest value here, and never invent a
word for a state a set already names. A status with no near value here, such as
`historical`, is not `accepted` and binds nothing.

| Field | Value | Meaning and when to use it |
| --- | --- | --- |
| `status` | `proposed` | Written and offered for a verdict; not in force. |
| `status` | `returned` | Sent back for revision, typically for failing the completeness gate; not a rejection. |
| `status` | `accepted` | In force for its stated scope, excluding any part an accepted successor replaced. |
| `status` | `rejected` | Refused; the proposed choice is not taken. |
| `status` | `deferred` | Deliberately not settled yet; the record states why. |
| `status` | `superseded` | Replaced in whole by the record `superseded-by` names. |
| `stage` | `none` | Nothing implemented yet; every proposal starts here. |
| `stage` | `implemented` | The change the decision calls for exists in the tree. |
| `stage` | `verified` | A signal observed this time confirms the implementation. |
| `class` | `strategy` | Direction, portfolio, or ownership of a body of work. Never accepted by an agent. |
| `class` | `contract` | An interface, schema, protocol or release boundary others build on. |
| `class` | `product` | What is built, for whom, and what it promises. |
| `class` | `working` | A local, reversible choice inside one team's own scope. |
| `reversibility` | `reversible` | Undone at negligible cost; decide fast and revisit. |
| `reversibility` | `costly` | Undone only by paying real migration or rework cost. |
| `reversibility` | `irreversible` | Cannot be undone; needs a human verdict before acting. Never accepted by an agent. |

### Body sections

In this order; extra sections, such as open questions for the decider, may
follow, but none of these is dropped.

| Section | Holds |
| --- | --- |
| Context | The situation that forces a choice, and what changes if nobody chooses. |
| Decision | The choice, one paragraph, present tense. Frozen once accepted. |
| Options considered | Every option, including the one not taken and why. The part a later reader needs most. |
| Default if unanswered | What happens if the question is never settled, and what that costs. |
| Timeline and scope | The horizon the decision holds to, what is in scope, and what is explicitly out. |
| Verification | `Done when` and `Verify by`, written before acceptance. |
| Consequences | What it makes easier, what it makes harder, and what it forecloses. |

### Changes after acceptance

| Change | How |
| --- | --- |
| Wording fix or added context | Dated clarification banner in the record, stating what changed and that the choice is unchanged. |
| Pointer to a later related record | Dated pointer banner naming that record, when it addresses something this text mentions without replacing it. |
| Choice replaced in part | New record with `supersedes` naming the old one and stating the part it replaces. The old record stays `accepted`, gets no `superseded-by`, and gains a dated banner at the top naming the new record, the part replaced and that the rest stands. |
| Choice replaced in whole | New record with `supersedes`; old record `status: superseded` with `superseded-by`, text preserved. |
| Implementation lands or is confirmed | Advance `stage` and update the index; the verdict and text stay unchanged. |

### Index and files

- **Index file:** the folder's `index.md`, or `README.md` where the folder
  already uses it. One row per record with ID (linked to the file), Title,
  Status, Stage, Decided and Decider; `—` for a field not yet set. Follow the
  folder's existing casing of values.
- **Index upkeep:** update it in the same change that adds a record or changes
  an indexed field. When the folder is part of a rendered documentation site,
  add the record to that site's navigation for the folder too.
- **Index checks:** every record file appears in the index, and every index row
  resolves to a file.
- **File name:** follow the configured id and folder convention; otherwise use
  `<number>-<kebab-case-title>.md` with the next number and existing padding.
- **File header:** copy the header the folder's records already carry, such as
  a copyright comment after the front matter.
- **Citations:** a `Decision: <id>` commit trailer, the id in the pull request
  body, and the id on the work item.

### Records kept in Cratis Direct

Use the Direct MCP server for an interactive session (connect via
`cratis-platform-build-application`). Scope narrows applicability, not access.

- **`direct_decisions_in_force` (`direct:read`)** — consult visible accepted records, in full. Omitted filters include records that might apply.
  - `product` — optional visible product name or id (up to 100 characters); omit when unknown or spanning products.
  - `repository` — optional `owner/name` (up to 200 characters); omit when unknown or spanning repositories.
  - `path` — optional repository-relative changed path (up to 500 characters); ignored without `repository`. For multiple paths, query each and deduplicate, or omit `path` and check the returned scope.
  - `cursor` — omit on the first page; send `nextCursor` from the previous page with the same filters until `complete` is true and `nextCursor` is empty.
  - `limit` — page size from 1 to 50; omit unless a different page size is needed.
- **`direct_decision_get` (`direct:read`)** — read one visible record in any status, including complete text, return reason, replacement links and revision.
  - `record` — required decision number (such as `DR-012`) or identity, up to 100 characters.
- **`direct_decision_propose` (`direct:write`)** — submit a nonbinding proposal when Direct owns the choice and the write is authorized. Each Markdown text section can be up to 8,000 characters.
  - `title` — required headline, up to 200 characters.
  - `kind` — required class: `strategy`, `contract`, `product` or `working`.
  - `reversibility` — required cost of undoing it: `reversible`, `costly` or `irreversible`.
  - `context` — required reason a choice is needed.
  - `choice` — required text of the decision.
  - `optionsConsidered` — required alternatives and why they were not taken.
  - `defaultIfUnanswered` — required fallback and its cost.
  - `timelineAndScope` — required horizon and in/out scope in prose; set the filters below separately.
  - `harness` — required harness name for provenance, not authority.
  - `session` — required non-secret session identifier; like `harness`, 1–100 ASCII letters, digits, `.`, `_`, `:` or `-`.
  - `idempotencyKey` — required retry key; reuse only with identical arguments and use a new key for a correction or a different proposal.
  - `verification` — optional to the API; supply `Done when` and `Verify by` so implementation can be checked.
  - `consequences` — optional to the API; record tradeoffs for later readers.
  - `product` — optional visible product name or id; omitting removes the product restriction.
  - `repositories` — optional array of strings: `owner/name` for an entire repository or `owner/name:path-glob,another-glob` for specific paths; at most 50 repositories and 50 globs per repository. Omitting removes the repository restriction. Omitting both scope fields makes the proposal organization-wide.
  - `replaces` — optional number or identity of an accepted predecessor; acceptance replaces the whole record, not just the changed text.
- **`direct://knowledge/decisions`** — read-only index of visible records in all statuses; use to discover records, not as a substitute for reading them.
- **Single-record resource** — append `/{record}` to the index URI to read the full record by number or identity instead of calling the tool.
- **Direct REST** — on `/v1/decisions`, use GET for in-force records or POST to propose; append `/{record}` for a single-record GET.
- **Direct worker callback** — use the assigned work's authenticated decision URL for the same three operations when running as a Direct worker, not as a signed-in member.
- **Direct Inbox** — an active signed-in member other than the proposer accepts the persisted proposal or sends it back with a reason. Either verdict on a `strategy` or `irreversible` proposal requires a maintainer; there is no machine verdict.

Direct has `proposed`, `returned`, `accepted` and `superseded`, not Markdown stages.
A submission result of `returned` without a record id is not a verdict on a
persisted proposal.

## How it is proven

- **Consult is complete or reported as incomplete.** Report which sets were
  checked, count distinct matches, and cite what governed the work. Verify the
  last Direct page had `complete` true and no `nextCursor`.
- **Verdict resolves in the owning store.** Markdown names the human and date;
  Direct reads back `accepted` with `decidedBy`. A proposal id proves submission,
  not acceptance; without an id an incomplete submission created no record.
- **Replacement is traversable.** Whole replacement links reach each other and
  only the successor binds. Partial Markdown replacement links via the banner
  and both accepted records bind their respective terms. New citations name
  the choices now in force; historical citations stay intact.
- **Markdown stage and index agree.** `implemented` means present in the tree;
  `verified` names the observed signal. Index entries and files resolve both ways.
