---
name: cratis-screenplay-edit-workspace
description: Use when changing an existing Screenplay model with identity preserved (renames, moves, property changes, typed or whole-document edits, diagnostic repairs, refactorings, file layout, model notes) through the Screenplay MCP propose, review and apply cycle or `screenplay rename`, or when recovering an interrupted apply. Not for writing a new slice (use cratis-screenplay-declare-slice), setting up a workspace or MCP client (use cratis-screenplay-onboard-workspace), or accepting changed behavior (use cratis-screenplay-accept-model).
compatibility: Requires the Screenplay CLI. Proposals, notes and recovery use the Screenplay MCP server.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-edit-workspace/SKILL.md -->

# Edit a Screenplay workspace

## Contents

- What a workspace edit is
- Choose the path
- Default path: rename a command input
- Review a proposal
- Runtime rules
- Capability catalog
- Off the default path
- Related skills

## What a workspace edit is

A model root holds `.play` documents and a `.screenplay/` folder of sidecars:

| File | Holds | Treatment |
| --- | --- | --- |
| `identities.json` | Application identity, document IDs, keys and paths, the semantic and event identity catalog | Commit with the source |
| `notes.json` | Model notes: questions, tasks, review notes, issue links | Commit with the source |
| `release-baseline.json` | Admitted event revisions | Commit; written only by the CLI release admission, never by MCP |
| `pending.json` | Journal of one in-progress apply | Never delete; resolve it through recovery |

Semantic identities track modules, features, slices and declarations; event identities track stored contracts. Planned renames and moves preserve both, so stored events, notes, diffs and exports follow the element.

Use MCP and the CLI, not an application SDK. MCP edit steps:

1. **Open.** `open-workspace` reads disk bytes and identity state, returning `revision` (source), `catalogRevision` (identity catalog), `notesRevision`, `applicationIdentity`, and notes, baseline and container-identity status.
2. **Propose.** A proposal tool pins those revisions, parses in final import placement, checks references and identity continuity, binds when asked, and keeps the result for this connection. It never writes files.
3. **Apply.** `apply`, the only source write, rechecks revisions and disk bytes, journals to `pending.json`, installs source, identity state and notes together, verifies, then removes the journal. Only `apply` and `recover-workspace` write; recovery always needs separate approval.

`read-ast` returns handles (`revision`, `documentId`, `path`) that name one occurrence in one revision. MCP addresses are typed `{kind, parts}` objects, taken from `read-ast` items or the `read-workspace` `semantics` view. The CLI uses dotted addresses such as `Hotel.Bookings.ReserveRoom`. Names are illustrative.

Proposal settings:

- `validation`: `Authoring` (the usual default) parses, places and checks references; `Executable` also requires the whole model to bind.
- `referencePolicy`: `Safe` (default) refuses newly unresolved references; `Draft` records them as deliberate reference debt.
- `formatting` is consent to how source is written: `PreserveTrivia` patches bounded spans, `PreserveExactSource` writes `propose-source` text verbatim, `CanonicalizeTouchedDocuments` reprints touched documents and can drop comments (see Formatting behavior in [the tool reference](references/mcp-tools.md)).

## Choose the path

| Need | Use |
| --- | --- |
| Rename a module, feature, slice, declaration, event source, stream, stream id part, example, specification or `provide` declaration | `propose-rename`; `screenplay rename` only when the rename is already approved and needs no preview |
| Move a slice to another feature, a feature to another module or feature, or one command, event, read model, projection, query, reaction or capture to another slice | `propose-move` |
| Add, rename or remove command, event or read-model properties along a mapping chain | `propose-property` |
| Change, add, remove or move specific nodes | `propose-ast` |
| Create, replace, move or remove whole documents as text, or repair a document that does not parse | `propose-source` |
| Fix a diagnostic that has a typed repair | `read-workspace` view `repairs`, then `propose-repair`; for `PLAY0470` start with `repair-intents` instead |
| Number enum members, extract an inline event, inline a standalone event | The matching refactoring tool |
| Split or collapse the file layout | `recommend-layout`, then `expand-layout` |
| Record a question, task, review note or issue link | `propose-model-notes` |

Edit `.play` text directly only if identity assignments stay unchanged (descriptions, comments, expressions). Use `screenplay format <file>` instead of aligning columns by hand; it changes only whitespace, so identities stay. Reopen afterwards. Adding, renaming, moving or removing identified elements, or moving or deleting mapped files, makes reopening, `export` and `diff` refuse (`IdentityReconciliationRequired`, `IdentityMappingConflict`). Restore the text and use a proposal or `screenplay rename`; add declarations with `propose-source` or `propose-ast`. A planner's refusal never permits global text replacement.

## Default path: rename a command input

The command `ReserveRoom` renames its input `guests` to `guestCount`; the event `RoomReserved` keeps its `guests` member.

1. Confirm the model root with the user, then call `open-workspace`. Keep `revision` and `catalogRevision`. If opening is blocked by a pending operation, recover first (see Off the default path).
2. Call `read-ast` with `expectedRevision`, `kind: "PropertySyntax"` and `name: "guests"`. From `page.items`, choose the occurrence owned by the command. The event payload and read-model members share the name, so check the owner and source location. Keep its `handle`.
3. Call `propose-property` with `action: "rename"`, `target` (the handle), `expectedName: "guests"`, `newName: "guestCount"`, `expectedRevision`, `expectedCatalogRevision` and `validation: "Executable"`. Mappings are repaired without renaming the event payload.
4. Review the proposal (next section). The production mapping must read `guests = guestCount`: the event side unchanged, the command side renamed. Unrelated same-named fields appear in `property.notChanged`, untouched.
5. Call `apply` if the proposal matches the requested edit exactly; otherwise show it at these revisions and get approval. Pass `proposalId` and the **before** `expectedRevision` and `expectedCatalogRevision`. Require `success: true`, then read `status` and `recovery`.
6. Continue from the returned revision; old handles and every other proposal are now stale. Compile the model and run its specifications with the CLI. Commit the `.play` changes together with `.screenplay/identities.json`.

## Review a proposal

Each proposal result has a one-paragraph `summary` for reporting. Check the details before apply:

- `read-proposal` with `view: "changes"`; if `droppedCommentCount` is not zero, also `view: "dropped-comments"`.
- `view: "before"` and `view: "after"` with each changed `documentId` return exact bytes as base64 pages.
- `view: "diagnostics"` (authoring checks) and `view: "executable-diagnostics"`. `introducedExecutableErrors` must be empty; otherwise fix them in a new proposal.
- `stateChange` shows identity state before and after; `workspace-state` `view: "before"`/`"after"` with the proposal ID pages the exact identity bytes.
- `orphanedNotes` lists notes whose anchor disappears. A null value with unreadable notes means unknown, not none.
- `view: "semantic-diff"` shows model-level changes. Read `view: "release-baseline"` when event contracts change and `view: "notes"` for notes proposals.
- Tool reports: `property.generations`, `moveReport`, `eventRename.mutability` and `eventRename.pinAdded`.
- `run-specifications` with `proposalId` runs the specifications against the retained candidate. If the candidate does not bind, the tool result has `isError: true`, `outcome: "unbound"`, the candidate's `executableDiagnostics` and `executed: 0`.
- Optional: if `tools/list` includes `visualize-model`, call it with `proposalId` to show the candidate on the board.

A valid proposal can still change the wrong thing, so check every changed reference.

## Runtime rules

- **Revisions are optimistic concurrency.** A stale source, catalog, notes, state or release-baseline revision is rejected. Reopen, read fresh handles and propose again. Proposals are never merged or rebased, and approval does not carry over.
- **Proposal refusals write nothing.** Branch on `failureKind`, not prose; `ProposalRejected` includes conflicts. No failed proposal is retained.
- **A failed `apply` is not always a no-op.** `ApplyRolledBack` or a refusal such as `StaleRevision` installed nothing; `RecoveryRequired` requires inspecting for a pending operation; `ApplyOutcomeUnknown`, `RequestFailed`, an unfamiliar kind, EOF or process failure after dispatch leave the outcome unknown (see Off the default path).
- **Apply invalidates.** After a successful apply, every handle and outstanding proposal is stale. One workspace is active; reopening or switching clears proposals.
- **Identity migrations below the planners.** With `propose-ast`, `propose-source`, `propose` or `expand-layout`, declare each renamed or removed identity in the migration arrays (see Identity migrations in [the tool reference](references/mcp-tools.md)); otherwise the proposal refuses with `InvalidIdentityMigration`.
- **Reference continuity.** Occurrence identity follows only exact correspondence or verified relocation. Removing and adding the same reference text without a match is refused as ambiguous. Changing text while changing owner is remove plus add, not a rename.
- **Event contracts.** Without a release baseline, an event rename pins the previous stored name with `id` unless `eventNeverPersisted: true`, and an event property change needs `newGeneration: true` (generation N+1) or `eventNeverPersisted: true` (edit in place). A baseline changes both rules. Read Event contract edits in [the tool reference](references/mcp-tools.md) before renaming or reshaping an event.
- **Release baseline.** Changing an admitted event shape refuses with `BaselinedRevisionChanged`; removing an admitted revision, `BaselinedRevisionMissing`. An unreadable baseline refuses only contract edits (`UnreadableReleaseBaseline`). `apply` refuses with `StaleReleaseBaseline` if the baseline changed after proposing.
- **Notes are separate.** Notes never block opening or source edits; an unreadable notes file only makes note tools refuse with `UnreadableNotes`.
- **Pending operations block** reads, opening and editing until recovered.
- **Trusted roots** (`MetadataPermissions`). Reads refuse a `.screenplay` folder others can write; writes and recovery need it owner-only and exclusive writer access.

## Capability catalog

Proposals require `expectedRevision` and `expectedCatalogRevision`. All accept `expectedReleaseBaselineRevision` except `propose`. Page with `offset` and `limit`, echoing the returned revision on continuation. See [the tool reference](references/mcp-tools.md) for arguments, defaults and views.

### Session and state

- `open-workspace` — open the root, initialize an empty root (`applicationName`), select a folder (`path`), or import `workspaceJson`. `includeContent` returns the export and diagnostics.
- `workspace-state` — identity state, container identity problems, notes and baseline status, interrupted operation and rollback safety; views `status`, `persisted`, `before`, `after`. Never repairs.
- `recover-workspace` (`operationId`) — roll back one interrupted operation. Writes; needs approval.
- `export-workspace` — canonical snapshot in base64 chunks for backup or transport, optionally of a proposal's candidate.

### Read and navigate

- `read-workspace` — page documents, semantics, event contracts, diagnostics, `repairs`, `repair-intents`, routes, streams and executable outputs.
- `repair-capabilities` — discover no-input `actions`, author-confirmed `intentActions`, evidence support and formatting.
- `read-ast` — AST occurrences with handles, owners and locations, filtered by `documentId`, `path`, `kind`, `name` or `semanticId`; `includeContent` returns typed nodes to edit and submit as replacements.
- `syntax-schema` (`kind`) — the supported AST kinds, or one kind's typed members; follow each `#/$defs/<Kind>` reference with another `syntax-schema` call, before building a node.
- `read-document` (`path`) — exact source bytes as base64 chunks.
- `merged-document` — the composed model as `source`, `syntax` or `both`.
- `describe-application` — model counts, or the logical children under a parent; trust it over directory names.
- `find-declaration` (`name`) and `search-declarations` (`match`: `exact`, `prefix`, `contains`) — locate declarations by name and kind.
- `declaration-details` (`address`, `kind`) — one declaration's properties, occurrences, productions, route, syntax and more, by `view`.
- `find-references` (`address`, `kind`) — every consumer, with roles; run it before a rename or removal.
- `dependencies` (`address`, `kind`, `direction`) and `dependency-graph` (edges, cycles, order, unresolved) — what depends on what.
- `trace-lineage` (`address`) — where a value comes from and where it goes.
- `diagnostics` — compiler findings, filtered by `checks`, `scope` or `document`.
- `list-storylines` — storylines with steps resolved, ambiguous or missing.
- `ui-profiles` — each UI profile's application shell, theme and shell diagnostics.
- `find-fixtures`, `find-assertion-gaps`, `find-specification-obligations` — specification assignments and origin, slices with no `then` assertion, per-declaration obligations (met or unmet).
- `find-modeling-smells`, `processing-record` — advisory modeling questions; the personal-data processing inventory.
- `list-release-baseline` — admitted event revisions, each `unchanged`, `changed` or `missing`.
- `list-model-notes` — notes by `anchor`, `scope`, `kind`, `state` or `ref`, as `items` or open-question `findings`.

### Propose

- `propose-rename` (`target`, `expectedName`, `newName`) — rename a logical declaration across files, repair proven typed references and keep identities. Optional `eventNeverPersisted`.
- `propose-move` (`target`, `newParent` as typed addresses) — move every fragment and migrate all identities; optional `targetHandle`/`newParentHandle` guard the occurrence. Does not rename events, change pins or move files.
- `propose-property` (`action`: `add`, `rename` or `remove`) — change a property along its mapping chain: rename or remove a `target` handle with `expectedName`, or add `name` and `type` to an `owner`. Event flags `newGeneration` and `eventNeverPersisted` depend on baseline admission (see Event contract edits in the tool reference).
- `propose-ast` (`formatting`) — node `operations` (`add`, `replace`, `remove`, `move`) and `documents` (`create-document`, `replace-document`, `move-document`, `rename-document-key`, `remove-document`) with typed nodes, plus identity migration arrays.
- `propose-source` (`formatting`, `documents`) — the same document operations with `.play` text in `source`; no node operations.
- `propose-repair` (`diagnosticCode`, `subject`, `formatting` as the discovered `requiredFormatting`) — apply one supported diagnostic repair. Conditional fields: `line` (`PLAY0565`, `PLAY0825` only), `destinationIntent` (`PLAY0470` only, required there), and `pinRepairEvidence` with `expectedRepairEvidenceRevision` where `repair-capabilities` allows it.
- `propose-number-enum-members`, `propose-extract-inline-event`, `propose-inline-event` (`subject`, `formatting: "CanonicalizeTouchedDocuments"`) — opt-in refactorings that refuse unless catalog assignments and comments are preserved.
- `recommend-layout` and `expand-layout` — advice, then a proposal for a `single`, `module`, `feature` or `slice` (default) file layout. With `Authoring` validation, `expand-layout` requires `formatting`.
- `propose` — exact byte edits on executable models: one top-level `operation` and its fields, or an `operations` batch, not both. Prefer `propose-source` for text.
- `propose-model-notes` (`expectedNotesRevision`, `operations`) — an atomic batch of `add`, `edit`, `resolve`, `reopen`, `reanchor` or `remove` notes; see [model notes and storylines](references/model-notes.md).

### Review, compare and apply

- `read-proposal` (`proposalId`, `view`) — the views in Review a proposal, plus implementation requirements, typed contexts, agent-exposure diff, production destinations.
- `run-specifications` — run all specifications, or those selected by `specification` or `scope`, on the current model or a proposal's candidate.
- `semantic-diff` (`before`, `after`: each `{workspace: "active"}`, `{path}` or `{workspaceJson}`, never a Git ref) — compare two models without touching the active workspace.
- `visualize-model` — only for hosts that render MCP Apps views: the board from disk, a proposal (`proposalId`) or a what-if `sketch` (never validated or written).
- `migrate` (`from`, optional `to` and `document`) — read-only language migration report, or one `document`'s migrated source; whole-root migration is in `cratis-screenplay-onboard-workspace`.
- `discard-proposal` (`proposalId`) — drop a proposal without writing.
- `apply` (`proposalId`, `expectedRevision`, `expectedCatalogRevision`) — install the reviewed proposal.

### CLI

- `screenplay rename <dotted-address> <new-name> [folder]` — the same plan and apply as MCP, written immediately with no preview. Add `--kind <Kind>` (`Command`, `EventContract`, `ReadModel`, …) when the address is ambiguous. Pins the stored name for an event without a baseline; with a baseline, retains an admitted event's stored name and adds no pin for an unadmitted event. Creates or updates `identities.json`. Exit `0` renamed, `1` refused, `2` could not run.
- `screenplay diff <before> <after> [--format json]` — matches declarations by persisted identity when both folders hold identities for the same application, and by address when at least one side has none (a rename reads as remove plus add). Two identity-bearing folders of different applications, or a folder whose sources no longer match its identity file, are refused. Exit `0` means it compared, not that nothing broke; `2`, it could not run.
- `screenplay <root> --open-questions report|fail [--scope <dotted>]` — report open model questions, or fail (exit `1`) when any remain in scope.

## Off the default path

- **A rename is refused.** Ambiguity, name capture, opaque code or text naming the old or new name, and unsupported spans refuse automation. Read the conflict's location and `find-references`, resolve the cause, then make explicit typed edits. Never replace text globally.
- **The target is a constraint, placement hook or picker query.** Constraint names are executable identity, so a safe rename refuses them; hooks and picker queries name the reference to change. Make coordinated typed edits if intended.
- **A document does not parse.** It has no node handles. Replace it with `replace-document`, giving `source` text in `propose-source` or a typed `node` in `propose-ast`; its document identity is kept.
- **A module or feature spans several files.** A logical header rename must cover every fragment in one batch, or use `propose-rename`. When edits overlap, replace their common containing subtree.
- **An apply's outcome is unknown or it was interrupted.** Never automatically retry. Reconnect and inspect `workspace-state` and disk. Roll back only a confirmed pending operation, with separate approval; see Resolve an interrupted or unknown apply in [the tool reference](references/mcp-tools.md).
- **`PLAY0470` reports mixed production destinations.** The author, never the server, chooses every destination: view `repair-intents`, then `propose-repair` with `destinationIntent`, then review `production-destinations` (see Establish production destinations in [the tool reference](references/mcp-tools.md)).
- **Notes are unreadable.** Resolve the merge conflict or restore known-good content, then read the notes again.

## Related skills

- `cratis-screenplay-declare-slice` — the language for the declarations you edit.
- `cratis-screenplay-onboard-workspace` — create a workspace and connect the MCP server.
- `cratis-screenplay-accept-model` — review changed behavior and the release baseline.
- `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`) — event generations and evolution.
