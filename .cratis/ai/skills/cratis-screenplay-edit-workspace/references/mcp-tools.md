<!-- cratis-ai-managed: skills/cratis-screenplay-edit-workspace/references/mcp-tools.md -->
# Screenplay MCP tool reference

## Contents

- Shared arguments and values
- Session and identity state
- Read and navigate
- Propose
- Event contract edits
- Establish production destinations
- Review, compare and apply
- Resolve an interrupted or unknown apply

## Shared arguments and values

`tools/list` returns 50 tools, or 51 with `visualize-model`. `visualize-model` is listed only when both conditions hold: the server was built with the board, and the client advertises the MCP Apps extension (`io.modelcontextprotocol/ui`) in its `initialize` capabilities, including `text/html;profile=mcp-app` if it supplies `mimeTypes`. Otherwise `tools/list` omits it, and calling it returns JSON-RPC error `-32602` (`Unknown tool 'visualize-model'.`) instead of a tool result. Claude Code does not advertise the extension, and changing its server registration does not add it. Names, kinds and enumeration values are case-sensitive. Only `apply` and `recover-workspace` write; every other tool is read-only or keeps an in-memory proposal.

| Argument | Shape and values |
| --- | --- |
| Handle (`target`, `subject`, `owner`, `parent`, `targetHandle`, `newParentHandle`) | `{revision, documentId, path}` copied from `read-ast`; valid only at that revision |
| Typed address | `{kind, parts: [{kind, key}, …]}`; the first part is `{kind: "Application", key: <applicationIdentity from open-workspace>}`. Read it from `read-ast` `address` or `read-workspace` view `semantics` |
| Dotted address + kind | `address` such as `Hotel.Bookings.ReserveRoom` with `kind` such as `Command`; a property is the owner's address followed by the member name, with kind `Property` |
| `validation` | `Authoring` (the usual default) parses, places and checks references, accepting syntax-only constructs; `Executable` also requires the whole model to bind. `propose` is executable-only, and so is `expand-layout` unless given `Authoring` |
| `referencePolicy` | `Safe` (default) refuses newly unresolved references; `Draft` records them as deliberate reference debt and still enforces parsing and identity continuity |
| `formatting` | `PreserveTrivia`, `PreserveExactSource`, `CanonicalizeTouchedDocuments` (narrower per tool, see Propose) |
| `includeContent` | What `true` adds depends on the tool: `open-workspace` adds the canonical `workspaceJson` export and diagnostics at the top level; `apply` adds them inside `workspace`; proposal tools that accept it add them to `before` and `after` and return the planned `changes`; `read-ast` adds each occurrence's typed `node` JSON; `find-declaration` returns whole declarations instead of summaries, in byte-bounded pages that can hold fewer than `limit` matches: continue with `nextOffset` and `expectedSourceRevision` until `nextOffset` is null, and on `ResponseTooLarge` use `read-document` pages or narrower `read-ast` children |
| `offset`, `limit` | Paging; continuation pages echo the returned revision (`expectedSourceRevision`, `expectedNotesRevision`, `expectedStateRevision` or `expectedReleaseBaselineRevision`) |
| Identity migrations | `semanticRenames` and `eventRenames`: `[{previousAddress, currentAddress}]` typed addresses; `retiredSemanticAddresses` and `retiredEventAddresses`: typed addresses. Accepted by `propose`, `propose-ast`, `propose-source`, `expand-layout`. Declare every renamed or removed identity: an event needs both its semantic and its event entry, and every assigned descendant must be included. `InvalidIdentityMigration` returns `identityMigrationIssues` naming the arrays to correct |

All proposal tools except `propose`, plus `read-proposal` and `apply`, accept `expectedReleaseBaselineRevision`. Although advertised for `propose`, the field is rejected in both forms. Branch on `failureKind` (in the tool result or JSON-RPC `error.data`), not the message.

## Session and identity state

| Tool | Required | Optional | Notes |
| --- | --- | --- | --- |
| `open-workspace` | — | `applicationName`, `path`, `workspaceJson`, `includeContent` | `applicationName` names a new model in an empty root. `path` chooses a folder (or a registered Git worktree of the startup root). `workspaceJson` reopens a canonical export but cannot overwrite a different persisted identity authority. Reopening or switching clears proposals |
| `workspace-state` | — | `view`, `proposalId`, `expectedStateRevision`, `offset`, `limit` | `view`: `status` (default), `persisted`, `before`, `after`. Reports `containerIdentities` (container reasons `ambiguous`, `idCollision`, `incomplete`; document reasons `unparsed`, `unplaced`), notes and baseline status, and an interrupted operation with its `operationId`. Never repairs |
| `recover-workspace` | `operationId` | — | Rolls back one interrupted operation. Success is `success: true`, `status: "RolledBack"`; otherwise `RecoveryRequired` keeps the marker and backups |
| `export-workspace` | `expectedRevision` | `proposalId`, `offset`, `limit` | Canonical snapshot in base64 pages; `proposalId` exports that candidate. Applied identities already survive restarts without an export |

## Read and navigate

| Tool | Required | Optional | Notes |
| --- | --- | --- | --- |
| `read-workspace` | `expectedRevision` | `view`, `scope`, `offset`, `limit`, `requirementId`, `subject`, `authoringKey`, `screens`, `expectedCatalogRevision`, `expectedModelRevision`, `expectedAttachmentManifestRevision`, `expectedDescriptorContractRevision`, `expectedRepairEvidenceRevision` | Views: `documents`, `semantics`, `eventContracts`, `diagnostics`, `executable-diagnostics`, `implementation-requirements`, `handler-intents`, `handler-intent-details` (needs `requirementId`), `named-rule-intents`, `named-rule-intent-details` (needs `subject` or `requirementId`), `operation-intents`, `operation-intent-details`, `system-intents`, `system-intent-details`, `ordered-productions`, `event-sources`, `event-streams`, `event-source-details`, `event-stream-details` (the four `*-details` views for operations, systems, sources and streams need `authoringKey`), `command-routes`, `event-source-diagnostics`, `typed-contexts`, `source-map`, `repairs`, `repair-intents`, `executable-model`, `api-description`, `ui-contract`, `capability-manifest` |
| `read-ast` | `expectedRevision` | `documentId`, `path`, `kind`, `name`, `semanticId`, `view`, `includeContent`, `offset`, `limit` | `view`: `nodes` or `children`. Items carry `handle`, owner, location, `address` and semantic ID. Parser diagnostics only |
| `syntax-schema` | — | `kind`, `offset`, `limit` | Without `kind`, the list of AST kinds; with it, that kind's typed members; follow each `#/$defs/<Kind>` reference with another `syntax-schema` call for that kind |
| `read-document` | `path` | `offset`, `limit`, `expectedSourceRevision` | Exact original bytes, base64 pages |
| `merged-document` | — | `view`, `offset`, `limit`, `expectedSourceRevision` | `view`: `source`, `syntax`, `both`. Rejects rather than truncates oversized output |
| `describe-application` | — | `view`, `parent`, `kind`, `scope`, `document`, `descendants`, `offset`, `limit`, `expectedSourceRevision` | `view`: `summary`, `children`, `declarations` |
| `find-declaration` | `name` | `kind`, `scope`, `document`, `descendants`, `includeContent`, `offset`, `limit`, `expectedSourceRevision` | Exact name, every contributing location |
| `search-declarations` | — | `name`, `match`, `kind`, `scope`, `document`, `descendants`, `offset`, `limit`, `expectedSourceRevision` | `match`: `exact`, `prefix`, `contains` |
| `declaration-details` | `address`, `kind` | `view`, `offset`, `limit`, `expectedSourceRevision` | `view`: `summary`, `properties`, `occurrences`, `commands`, `specifications`, `produces`, `response`, `inputs`, `phases`, `values`, `generatedValues` (kind `Example`: generated specification example values), `caller` (kind `Persona`: caller synthesis), `cases`, `streams`, `route`, `dependencies`, `syntax` |
| `find-references` | `address`, `kind` | `offset`, `limit`, `expectedSourceRevision` | Semantic incoming references with owners and roles, not a list of rename edits |
| `read-occurrences` | `expectedRevision` | `target`, or `path`/`documentId` with 1-based `line` and UTF-16 `column`; `offset`, `limit` | Exact identifier spans in saved files, or `rename.reason` with no partial spans. An ambiguous position returns `candidates`. Use `target.handle` and `target.name` as `target` and `expectedName` in `propose-rename`. Discover this tool through `tools/list`, not `repair-capabilities` |
| `dependencies` | `address`, `kind` | `direction`, `descendants`, `document`, `offset`, `limit`, `expectedSourceRevision` | `direction`: `incoming`, `outgoing` |
| `dependency-graph` | — | `view`, `from`, `to`, `scope`, `direction`, `kinds`, `includeTestOnly`, `evidenceLimit`, `offset`, `limit`, `expectedSourceRevision` | `view`: `edges`, `cycles`, `order`, `unresolved`, `declarations`. `from`: `slice`, `feature`, `module`; `to` adds `context`. `kinds`: `usesFactsFrom`, `reactsTo`, `decidesFrom`, `asks`, `shows`, `verifiedWith`, `outsideTheModel` |
| `trace-lineage` | `address` | `direction`, `offset`, `limit`, `expectedSourceRevision` | `direction`: `upstream`, `downstream`, `both`. Address is a property or a screen field |
| `diagnostics` | — | `checks`, `scope`, `document`, `offset`, `limit`, `expectedSourceRevision` | `checks`: comma-separated names or codes, or `all` |
| `list-storylines` | — | `name` | Steps are `resolved`, `ambiguous` or `missing` |
| `ui-profiles` | — | `name` | Shell, theme and shell diagnostics per UI profile |
| `find-fixtures` | — | `specification`, `case`, `role`, `property`, `value`, `scope`, `document`, `offset`, `limit`, `expectedSourceRevision` | Effective specification assignments and their origin |
| `find-assertion-gaps` | — | `scope`, `document`, `offset`, `limit`, `expectedSourceRevision` | Slices with no `then` assertion |
| `find-specification-obligations` | — | `scope`, `document`, `offset`, `limit`, `expectedSourceRevision` | Met or unmet obligations per declaration |
| `find-modeling-smells` | — | `scope`, `document`, `eventFanOutThreshold`, `propertyFanInThreshold`, `offset`, `limit`, `expectedSourceRevision` | Thresholds 1–200, default 5. Advisory only |
| `processing-record` | — | `controllerName`, `controllerContact`, `offset`, `limit`, `expectedSourceRevision` | Declared personal-data processing inventory, one row per purpose |
| `list-release-baseline` | — | `offset`, `limit`, `expectedReleaseBaselineRevision` | Admitted revisions as `unchanged`, `changed` or `missing`; baseline status `absent`, `valid` or `unreadable` |
| `list-model-notes` | — | `anchor`, `scope`, `kind`, `state`, `ref`, `view`, `evidenceIds`, `offset`, `limit`, `expectedNotesRevision` | See [model notes and storylines](model-notes.md) |
| `repair-capabilities` | — | — | `actions`: each no-input typed repair with its required formatting and whether it supports pinned evidence. `intentActions`: repairs that need author input (`PLAY0470`, see Establish production destinations). Also reports the structured-failure contract, including `ApplyOutcomeUnknown` |
| `recommend-layout` | — | — | Advice only |

For `read-occurrences` continuations, pass `page.nextOffset` with the same selection and `expectedRevision`. This read does not check the new name or show incidental edits such as event pins. If the rename requires canonical formatting or edits beyond identifier replacements and event pins, use `propose-rename` for the preview.

## Propose

Every tool here also takes `expectedRevision` and `expectedCatalogRevision`. Default formatting is `PreserveTrivia` where a tool has a default.

| Tool | Required | Optional | Notes |
| --- | --- | --- | --- |
| `propose-rename` | `target` (handle), `expectedName`, `newName` | `eventNeverPersisted`, `formatting`, `validation`, `includeContent` | Logical rename across fragments and files; targets include examples, specifications and `provide` declarations |
| `propose-move` | `target`, `newParent` (typed addresses) | `targetHandle`, `newParentHandle`, `formatting`, `validation`, `includeContent` | Slice → feature; feature → module or feature; command, event, read model, projection, query, reaction or capture → slice. Files stay put |
| `propose-property` | `action` | rename/remove: `target`, `expectedName` (rename adds `newName`), `alsoRename`, `alsoRemove` (`[{target, expectedName}]`). Add: `owner`, `expectedOwnerName`, `name`, `type`, `optional`, `hops` (`{at, name}` declaration hop or `{at, value}` mapping hop), `fixtureValue`. Both: `newGeneration`, `eventNeverPersisted`, `formatting`, `validation`, `includeContent` | `action`: `add`, `rename`, `remove`. Reference policy is always `Safe` |
| `propose-ast` | `formatting` | `operations`, `documents`, `validation`, `referencePolicy`, `includeContent`, identity migrations | Node `operations`: `add` (`parent`, `member`, `node`, optional `index`, `expectedParent`), `replace` (`target`, `node`, optional `expected`), `remove` (`target`, optional `expected`), `move` (`target`, `parent`, `member`, optional `index`, `expected`, `expectedParent`). `documents` take a typed `node` |
| `propose-source` | `formatting`, `documents` | `validation`, `referencePolicy`, `includeContent`, identity migrations | `documents` take `.play` text in `source` |
| `propose-repair` | `diagnosticCode`, `subject` (handle), `formatting` | `line`, `includeContent`, `pinRepairEvidence`, `expectedRepairEvidenceRevision`, `destinationIntent` | `formatting`: `CanonicalizeTouchedDocuments` or `PreserveTrivia`; use the `requiredFormatting` from view `repairs`. `line` only for a `PLAY0565` concept-line repair (omit it and use a document-root subject for every line) or to pick one of several `PLAY0825` authorize directives. `destinationIntent` is required for `PLAY0470` and rejected on every other repair. For `PLAY0166` and `PLAY0478` only, use `pinRepairEvidence: true` with `expectedRepairEvidenceRevision` from a `read-workspace` `diagnostics` or `repairs` page. The retained proposal reports `repairEvidence: {beforeRevision, candidateRevision}`; apply enforces the pin |
| `propose-number-enum-members` | `subject`, `formatting` | `validation`, `includeContent` | `formatting` must be `CanonicalizeTouchedDocuments`. Wholly unnumbered enums only |
| `propose-records` | `name` (PascalCase), `properties` (one or more `name:Type`) | `references`, `search`, `slices`, `into`, `module`, `feature`, `plural`, `includeContent` | Previews the standard record scaffold, identical to `cratis screenplay scaffold records --dry-run`, through the normal `propose-source` review path. |
| `propose-extract-inline-event` | `subject`, `formatting` | `validation`, `includeContent` | As above; moves an inline event into its slice |
| `propose-inline-event` | `subject`, `formatting` | `validation`, `includeContent` | As above; folds a standalone event into its single producing production |
| `expand-layout` | — | `layout`, `validation`, `formatting`, `referencePolicy`, `includeContent`, identity migrations | `layout`: `single`, `module`, `feature`, `slice` (default). Executable unless `validation: "Authoring"`, which then requires `formatting` |
| `propose` | `operation` or `operations` (never both) | `includeContent`, identity migrations | Exact bytes, executable models only; prefer `propose-source` for text. Two forms: one `operation` with that operation's fields at the top level (`{operation: "remove-document", documentId, …}`), or `operations: [{operation, …fields}]` with 1–256 entries. Rejects `expectedReleaseBaselineRevision`. Operations: `add-document` (`path`, `bytesBase64`; use the batch form for optional `stableKey`, ignored in the singular form), `replace-document` (`documentId`, `bytesBase64`), `move-document` (`documentId`, `path`), `rename-document-key` (`documentId`, `stableKey`), `remove-document` (`documentId`), `update-slice-description` (`semanticId`, `expectedDescription`, `description`) |
| `propose-model-notes` | `expectedNotesRevision`, `operations` | — | See [model notes and storylines](model-notes.md) |

Document operations for `propose-ast` and `propose-source`:

| Operation | Fields |
| --- | --- |
| `create-document` | `stableKey`, `path`, `source` or `node`; optional `encoding` (`Utf8`, `Utf8WithBom`) |
| `replace-document` | `documentId`, `source` or `node`; repairs a document that does not parse |
| `move-document` | `documentId`, `path` |
| `rename-document-key` | `documentId`, `stableKey` |
| `remove-document` | `documentId` |

Formatting behavior: `PreserveTrivia` patches identifiers, literal values, whole property mappings and event pins, keeps comments, line endings and BOM, and refuses anything structural. An identifier-only rename keeps the author's mapping alignment whitespace. `PreserveExactSource` writes `propose-source` text verbatim, with its comments, spacing and line endings; for typed edits it refuses anything that needs printing. `CanonicalizeTouchedDocuments` reprints touched documents with the same column alignment as `screenplay format` and reports `droppedCommentCount`.

## Event contract edits

- **Renames.** Systems and abilities are not rename targets; edit the declaration and its `invokes <System>.<Ability>` lines together with `propose-source`. Their invocations do not block unrelated renames. Without a release baseline, `propose-rename` pins the previous stored name with `id`; `eventNeverPersisted: true` skips the pin, so set it only when no events of that type were ever stored. With a baseline, an admitted event keeps its stored name and refuses `eventNeverPersisted`; an unadmitted event gets no pin. A pin that differs from the display name makes the executable model carry stored names, which consumers must explicitly admit. Source and stream renames never add pins; add `id` with a typed edit when stored names matter.
- **Property changes.** Without a baseline, choose exactly one: `newGeneration: true` appends generation N+1, `eventNeverPersisted: true` edits generation N in place. An event outside the baseline edits in place with no flag; an admitted event accepts only `newGeneration` (otherwise `BaselinedRevisionImmutable`). `mutability.basis` reports the case. Historical generations are read-only, and inline events must be extracted first, except a removal with `newGeneration`, which extracts in the same proposal. A new generation still needs a transformation before deployment.

## Establish production destinations

`PLAY0470` reports that a command's event productions mix destination defaults. It has no no-input repair: the author chooses every destination, and binding the candidate establishes those choices without proving them correct. There is no executable before-model to preserve.

1. Confirm `repair-capabilities` lists `PLAY0470` under `intentActions`, not `actions`: intent version 1, `Executable` validation, `CanonicalizeTouchedDocuments`, individual review, no fix-all and no pinned evidence.
2. Page `read-workspace` with `view: "repair-intents"` and the current `expectedRevision`. Collect every row for the command, including repeated events, conditional productions and productions that already have an explicit `for`. Rows carry command and production handles, diagnostics, existing expressions, conditions and route context. Discovery is not permission to choose for the author.
3. Call `propose-repair` with both expected revisions, `diagnosticCode: "PLAY0470"`, the command handle as `subject`, `formatting: "CanonicalizeTouchedDocuments"` and `destinationIntent: {version: 1, productions: [{subject, for, route}, …]}`. Supply exactly one entry per production: `subject` is the production handle, `for` a non-null typed expression (shape from `syntax-schema`), and `route` either `{kind: "Legacy"}` or `{kind: "Named", source, stream}` with the exact declaration handles. Existing explicit expressions must match structurally, and a named route must be confirmed unchanged.
4. Review with `read-proposal`: `production-destinations` (each production's original and submitted expression, resolved property and type, candidate routing), `production-destination-identities` (new assignments), `before`/`after` bytes, `diagnostics` and `executable-diagnostics`. The summary states `baselineExecutableAvailable: false` and `preservationProven: false`.
5. Apply that exact proposal if it matches the requested repair; otherwise get approval.

Only missing `for` expressions change. A missing, duplicate, stale or foreign entry, a retarget, a route mismatch, an unsupported expression, an unresolved import, a lost comment, an unrelated binding blocker or missing formatting consent refuses the whole proposal; there is no partial candidate.

## Review, compare and apply

| Tool | Required | Optional | Notes |
| --- | --- | --- | --- |
| `read-proposal` | `proposalId` | `view`, `documentId`, `offset`, `limit`, `expectedSourceRevision`, `expectedNotesRevision`, `expectedDescriptorContractRevision`, `expectedRepairEvidenceRevision` | `view`: `changes`, `before` and `after` (need `documentId`), `diagnostics`, `executable-diagnostics`, `implementation-requirements`, `typed-contexts`, `dropped-comments`, `semantic-diff`, `agent-exposure-diff`, `notes`, `release-baseline`, `production-destinations`, `production-destination-identities` |
| `run-specifications` | — | `proposalId`, `specification`, `scope`, `offset`, `limit`, `expectedSourceRevision`, `verbose` | `specification` is an exact address or semantic ID. Read-only; a proposal run uses the retained candidate |
| `semantic-diff` | `before` or `beforeWorkspaceJson`; `after` or `afterWorkspaceJson` | `offset`, `limit`, `expectedSourceRevision`, `includeAgentExposure` | Select one form per side: `{workspace: "active"}`, `{path}`, `{workspaceJson}`, or the top-level `*WorkspaceJson` string. Supply a complete canonical export, not a Git ref. Persisted identities must name the same application; only a missing persisted catalog permits address matching. `includeAgentExposure: true` compares agent exposure instead of structure |
| `visualize-model` | — | `proposalId`, `sketch`, `knownRevision` | No arguments draws the disk model; `sketch` overlays whole `.play` documents and is never validated or written. A full result carries a `revision`; pass it back as `knownRevision` when polling the disk model to get `unchanged: true` without the model while nothing changed |
| `migrate` | `from` | `to`, `document` | Read-only migration report; with `document`, that document's migrated source |
| `discard-proposal` | `proposalId` | — | Drops a proposal |
| `apply` | `proposalId`, `expectedRevision`, `expectedCatalogRevision` | `includeContent`, `expectedRepairEvidenceRevision` | Pass the revisions the proposal was made at. Check `success`, `status` and `recovery`; see Resolve an interrupted or unknown apply |

`authoringDiagnosticCount` counts diagnostics raised while proposing, including the `PLAY0288` canonical-printing notice. `after.readiness` counts diagnostics of the resulting source alone.

Diagnostic results from `diagnostics`, `open-workspace` and proposals can carry the warning `PLAY1220`: a mapping source, condition or capture `when` clause with `&&`, `||` or a call. Rewrite it in Screenplay terms instead of suppressing it.

## Resolve an interrupted or unknown apply

Keep the reviewed before/after evidence for source, identities and notes until apply is confirmed. `ApplyRolledBack` or a specific pre-write refusal such as `StaleRevision` did not install the proposal. `RecoveryRequired` calls for checking the journal. Cancellation notifications are ignored, and EOF, process failure, `ApplyOutcomeUnknown`, `RequestFailed` or an unfamiliar kind after dispatch do not establish whether disk changed, even with `success: false`. Never retry automatically.

- **Pending:** Reconnect to the same root and inspect `workspace-state`. Confirm the pending `operationId`, check rollback safety and conflicts, stop competing writers and get separate approval. Call `recover-workspace` with that ID and require `success: true` and `status: "RolledBack"`. If recovery refuses, keep the marker and backups; resolve conflicting external edits before trying recovery again. Never delete `pending.json` or identities to clear the block.
  - `stateChange: null` with a `stateChangeReason` is an expected status during recovery: the connection has no retained plan for that `proposalId`.
  - If recovery cannot establish that apply installed the named file, compare that file with its backup, if there is one. Move the user's own file out of the model root before trying again. A journal from an older server lacks the needed confirmation, so there move the named file aside; rollback then continues if nothing else conflicts.
- **Rolled back, but opening is refused:** Rollback leaves unrelated `.play` files untouched, and `open-workspace` can still refuse one: a malformed or oversized file fails source validation, and a valid file missing from the restored identities gives `IdentityMappingConflict`. With the user's agreement, move that file out of the model root and reopen. If it belongs in the model, add it with an explicit add-document proposal.
- **Not pending:** Reopen the root and compare disk against the reviewed plan, including changed source bytes, persisted identities and notes. Workspace `revision` and `catalogRevision` alone cannot distinguish a notes-only apply; compare the current notes revision against `beforeNotesRevision` and `afterNotesRevision` from the notes view. If disk matches only the after-state, treat it as installed. If it matches only the before-state, make a fresh proposal for renewed approval if the change is still wanted. If evidence is missing, mixed or inconclusive, stop and reconcile with the owner rather than replaying.
