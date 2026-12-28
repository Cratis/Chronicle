---
name: cratis-direct-decision-records
description: Use when a repository's decision records are kept in Cratis Direct and the task is to register a repository's decision folder, bring its records in or keep the files and Cratis Direct in step, write a record file Direct reads correctly, propose a decision, or hand a verdict to the person who gives it. Not for deciding whether a choice needs a record or writing a repository-only record (use cratis-engineering-decision-record).
license: LICENSE
compatibility: Requires an MCP client signed in to the Cratis Direct server for the proposal and read tools.
---
<!-- cratis-ai-managed: skills/cratis-direct-decision-records/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Decision records in Cratis Direct

Cratis Direct keeps an organization's decision records next to the repositories they bind. A repository's decision folder and Direct hold the same records: Direct reads the files in, can write its own records back, and shows who proposed, who decided and what is waiting. Whether a choice deserves a record, and the shape of the record, belong to `cratis-engineering-decision-record`; this skill is the Direct side of it.

## Default path

1. **Consult before acting.** Read what already binds the paths you will touch with `direct_decisions_in_force` (`repository`, optionally `path`), following `nextCursor` until `complete`. Read a match in full with `direct_decision_get` before relying on it. A decision that is `proposed`, `returned`, `deferred` or `rejected` binds nothing. Done when you can name each accepted record that governs the work, or report the consult incomplete.
2. **Register the repository's folder (a person does this in Cratis Direct).** On the **Decisions** page a maintainer chooses **Repositories**, connects the repository and names the folder, the branch (empty for the default branch) and whether the copy holds records that apply or all records. You cannot do this through MCP; ask the person to. The maintainer also sets the numbering (prefix, three or four digits, counted for the organization or per repository) so new numbers continue an existing series, because a number is never reused or rewritten. Done when the repository shows its folder in the dialog.
3. **Bring the files in.** The repository's **Sync** button reads the folder and shows what it found; the person takes over what they choose. A sync is a live status: it shows as running, with progress, on the page and in the dialog without a refresh. Re-reading an unchanged file appends nothing. A file that would change an accepted decision is shown as a conflict and not applied; the way on is a clarification or a successor, never an edit to the accepted text.
4. **Choose one-way or two-way.** By default the files flow into Cratis Direct only. **Two-way sync** also writes Direct's own records (proposed or decided in Direct) back to the folder, by pull request or by a commit to the branch. Direct never overwrites a file somebody changed outside it: it reports the drift and the person imports the change or overwrites the file. Records from before two-way sync was switched on are history and are not written. Under `cratis/direct` the folder is this copy, never the record: write no verdict into it and keep no second Markdown process beside Direct, because two sources of truth drift.
5. **Write files Direct reads correctly.** Name the record in front matter: `id`, `title`, `status`, `decided` (the date), `class`, `reversibility`, `applies-to` (path globs) and the person who decided it in `decider` (or `deciders`, `decision-makers`, `decided-by`). A line `Owner: <name>` or `Decided by: <name>` in the body is read when the front matter names nobody. Direct reads `accepted`, `approved`, `adopted`, `decided`, `implemented`, `ratified` and `resolved` as accepted; `implemented` also sets the stage. A status it does not know is imported as proposed, which binds nothing, and the sync says so. Name a person, never "TBD": a decided record that names nobody shows as not named in the file. Name the file `<id>-<slug>.md`, the name Direct writes back, and keep its state in `status` and `stage`, never in a prefix: a state in the name forces a rename on every verdict. Keep the repository's own extra front matter where it is; Direct keeps what its model has no place for. Bring a folder written before Direct to this format before its first sync, taking each `decided` date and `decider` from the record or its history, so no accepted record imports as proposed. A record that must change after acceptance gets a clarification or a successor that `supersedes` it, because Direct refuses a file that edits accepted text.
6. **Propose through MCP.** Use `direct_decision_propose` with every required section, the owning repository first, a fresh `idempotencyKey` per intended change, and `replaces` when it supersedes an accepted record. `returned` with no id means nothing was recorded: fill what `missing` lists and send it again with a new key. Done when the response carries an id; read the record back with `direct_decision_get` and give the person its number.
7. **Hand the verdict to a person.** Accepting, returning, rejecting and deferring are verdicts a signed-in person gives from the record's dialog or the Inbox, within who may accept (a setting on the decision records page). No MCP tool gives one, and a session never accepts its own proposal or a colleague's by editing a file's status. Say what is waiting and who decides; keep working only within the records in force.

## Capability catalog

| Operation | Where | Who |
| --- | --- | --- |
| Read accepted decisions | `direct_decisions_in_force`, `direct_decisions_index`, `direct_decision_get`, `direct_decision_history` | Session with `direct:mcp:decisions.read` |
| Export for review | `direct_decisions_export`, `direct_decisions_history_export` | Session with `direct:mcp:decisions.read` |
| Propose or supersede; revise or withdraw your own proposal | `direct_decision_propose`, `direct_decision_revise`, `direct_decision_withdraw` | Session with `direct:mcp:decisions.propose` |
| Add a dated note to an accepted record | `direct_decision_clarify` | Session with `direct:mcp:decisions.propose`, as the record's proposer or a person who may decide it |
| Connect a folder, choose one-way or two-way sync, sync now | **Decisions** page, **Repositories** | A maintainer |
| Accept, return, reject, defer | A record's dialog or the Inbox | The person the organization lets accept |
| Clarify an accepted record, deprecate it, carry it into a story | The record's dialog | A person |

## When to stop or hand off

- No MCP connection or missing scope: ask the person to sign in again and approve the decision scopes; do not read the folder as if it were the whole set.
- The file and Direct disagree about an accepted record: report both, change neither, and let the person import the file's change or overwrite the file.
- A choice that needs no record, or a repository without Cratis Direct: `cratis-engineering-decision-record`.
- Starting governed work from an accepted decision: `cratis-direct-start-work`.

## Done when

The binding records are named, any proposal exists with its number and is waiting for a person, the repository's folder is registered and synced as the person chose, and no verdict was given by the session.
