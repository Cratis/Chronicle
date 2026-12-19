<!-- cratis-ai-managed: skills/cratis-screenplay-onboard-workspace/references/workspace-mcp.md -->
# Screenplay workspace requests

## Contents

- Open, discover and transfer
- Propose document and layout changes
- Map identities explicitly
- Read a proposal and apply or discard it
- Read the current workspace
- Inspect and recover durable state
- Preview migrations

## Open, discover and transfer

Use `open-workspace` before reading or proposing. Reopening or switching the workspace discards outstanding proposals on that connection.

- `path`: select an admitted physical model root; use it for a multi-root client or a registered Git worktree of the startup root.
  - **Another checkout:** when the server started with a root, another checkout of that repository is admitted only as a registered Git worktree (or the main checkout, when the server started in a linked worktree). Pass the worktree's checkout folder or its model folder; the server opens the same relative model folder there. Any other folder returns `RootChangeRefused`, with one exception: the model folder beside a code folder described below, which is admitted by its location alone and is not checked for Git membership.
  - **Checkouts that cannot be verified:** the switch to another checkout is refused for submodules and checkouts created with `--separate-git-dir`. Per-worktree configuration (`extensions.worktreeConfig` or a `config.worktree` file) refuses a switch to or from the main checkout; it is not checked when both the startup root and the requested root are registered linked worktrees. When a switch is refused, start a separate server connection rooted at that checkout's model instead.
  - **A model folder beside a code folder:** when the startup root is a folder named `Source` or `src` that holds no model yet (no `.play` files at its top or one level down, no `.screenplay` state), `path` may name a folder beside it that is missing, empty, or already holds `.play` files or `.screenplay` state. This needs no Git worktree, so a server started on a project's `src` can open `Screenplay` next to it.
- `applicationName`: name an uninitialized application instead of inheriting the folder name; must match the persisted name when identities already exist.
- `workspaceJson`: reopen the canonical snapshot from `export-workspace` against matching disk documents. It cannot replace a different persisted catalog or document mapping.
- `includeContent`: opt into inline snapshot and diagnostics when the workspace is small; page larger content instead.

Use `syntax-schema` to discover supported concrete syntax kinds; set `kind` for that kind's typed members, and follow each `#/$defs/<Kind>` reference with another `syntax-schema` call for that kind. Use `offset` and `limit` when listing kinds.

Use `export-workspace` to transfer or back up the snapshot. `expectedRevision` selects the exact current revision; with `proposalId`, use that proposal's candidate revision instead. Use `offset` and `limit` for byte pages. Follow `nextOffset` until absent or null, decode `bytesBase64` per page, and concatenate the decoded chunks to recover the complete UTF-8 JSON.

## Propose document and layout changes

`propose-source` parses the proposed whole documents in their final placement. The checked revision pair is required: send `expectedRevision` and `expectedCatalogRevision` from the current workspace. Send a `documents` array with exactly the operations needed:

- `create-document` with `stableKey`, root-relative `path` and `source`: add a file with an explicit durable document key; set `encoding: "Utf8WithBom"` only when a BOM is needed (`Utf8` is the other choice).
- `replace-document` with `documentId` and `source`: replace the text while retaining the file's identity and existing BOM policy.
- `move-document` with `documentId` and `path`: move the same document to a different root-relative path.
- `rename-document-key` with `documentId` and `stableKey`: change the stable key rather than expressing a new file as delete-plus-create.
- `remove-document` with `documentId`: remove a file; explicitly account for any assigned declarations removed with it.

Choose `formatting` explicitly for `propose-source`:

- `PreserveExactSource`: use supplied text, comments, spacing and line endings verbatim.
- `CanonicalizeTouchedDocuments`: permit canonical reprinting when exact formatting is not required.
- `PreserveTrivia`: patch supported bounded changes; refuses structural changes it cannot preserve safely.

Other proposal options:

- `validation`: use `Authoring` to check source-level intent, or `Executable` when the candidate must bind. Source acceptance alone does not establish executable readiness.
- `referencePolicy`: `Safe` requires reference continuity; use `Draft` only for intentionally incomplete work. It is not permission to drop assigned identities.
- `includeContent`: request inline snapshots and change details for small proposals; use paged review for exact bytes.
- `expectedReleaseBaselineRevision`: pin the baseline reviewed by the author when existing event contracts are under release control.

Call `recommend-layout` without arguments for advice before reorganizing. `expand-layout` requires the same revision pair and also accepts the proposal options and identity arrays; with `Authoring` validation, give explicit `formatting` consent. Set `layout` to `single` for a portable monolith, `module` for one file per module, `feature` for one per feature, or `slice` for one per slice. Split layouts use imports to preserve container placement, not restated headers.

## Map identities explicitly

Read `semantics` and `eventContracts` through `read-workspace` before moving, renaming or removing an assigned declaration below the automatic rename planner. Addresses are typed objects: `kind` plus `parts`, each part carrying `kind` and `key`. Map assigned descendants as well as the changed declaration, and update affected references in the same proposal.

- `semanticRenames`: preserve declaration identities at changed addresses with entries containing `previousAddress` and `currentAddress`.
- `eventRenames`: preserve assigned event-contract identities at changed addresses with the same entry shape. An assigned event also needs the semantic mapping.
- `retiredSemanticAddresses`: name assignments to retire only when the declarations are gone.
- `retiredEventAddresses`: retire removed event-contract assignments as well as their semantic assignments.

If `InvalidIdentityMigration` returns `identityMigrationIssues`, use its typed addresses and argument names to correct the batch. Do not treat renaming and retiring the same identity as interchangeable.

## Read a proposal and apply or discard it

`read-proposal` takes `proposalId`; use `offset` and `limit` to page the selected `view`. For list views the cursor counts items; for byte views it counts bytes. Follow the returned `nextOffset`, retaining the same selectors.

- `changes`: list changed document IDs, paths and byte counts to plan exact review.
- `before`: use `documentId` from `changes` to page the original bytes, if the file existed.
- `after`: use `documentId` to page candidate bytes, if the file will exist. Decode chunks separately and concatenate decoded bytes in order.
- `diagnostics`: review source authoring findings before approval.
- `executable-diagnostics`: check candidate binding separately.
- `implementation-requirements`: see candidate implementation attachment obligations.
- `typed-contexts`: inspect candidate wrapper context descriptors; on continuation, echo the first page's `descriptorContractRevision` as `expectedDescriptorContractRevision` (never a number from elsewhere; a mismatch returns `StaleRevision`). A state-entry body adds a pure `StateEntryBody` descriptor with no result and raises the serialized typed-context sidecar's `contractRevision` to 5 (later revisions add more); models without one keep their earlier sidecar revision. The sidecar revision is not the MCP paging revision.
- `dropped-comments`: check whether the reviewed edit loses comments.
- `semantic-diff`: review authored changes, identity continuity, event generations and direct indexed dependents; it does not prove equivalence or execution. Echo `sourceRevision` as `expectedSourceRevision` on continuation.
- `agent-exposure-diff`: review changes to the bound explicit operation allowlist, descriptions and scope, not effective authorization. An unavailable model is unknown, not an empty allowlist.
- `notes`: review note changes and orphaned note IDs on a notes proposal; send `afterNotesRevision` as `expectedNotesRevision` on continuation.
- `release-baseline`: review event mutability and frozen-contract violations; pass `expectedReleaseBaselineRevision` to pin the reviewed baseline.
- `production-destinations`: inspect the destination repair report for a retained `PLAY0470` proposal.
- `production-destination-identities`: review the identities newly enrolled by that repair.
- `expectedRepairEvidenceRevision`: carry the evidence pin for a proposal tied to pinned repair evidence.

Host hints: `apply` and `recover-workspace` report `readOnlyHint: false` and `destructiveHint: true`; every other tool reports `readOnlyHint: true` and `destructiveHint: false`, and all tools report `openWorldHint: false`. The server adds no confirmation parameter, so the host must ask for approval before these two calls. A recovery journal makes a write recoverable, not non-destructive.

Use `workspace-state` with the same `proposalId` to inspect identity-state changes separately from document bytes. Use `discard-proposal` with `proposalId` to drop the plan. `apply` needs approval, `proposalId`, `expectedRevision` and `expectedCatalogRevision` from the original base. Optionally send `expectedReleaseBaselineRevision` to pin the reviewed release baseline, `expectedRepairEvidenceRevision` for a pinned repair, or `includeContent` for inline snapshots of a small apply. The server verifies disk bytes and identities again; a stale plan must be rebuilt and reviewed. A journal enables recovery, not instant all-file visibility during a write.

## Read the current workspace

`read-workspace` requires `expectedRevision` from the open workspace and accepts `offset` and `limit`. Use the `view` that answers the question:

- `documents`: inventory and document IDs.
- `semantics`: declaration identities and typed addresses.
- `eventContracts`: assigned event-contract identities and revisions.
- `diagnostics`: source diagnostics; set `scope` to a model address only on this view for scoped diagnostics.
- `executable-diagnostics`: binding diagnostics.
- `implementation-requirements`: attachment obligations; use `expectedAttachmentManifestRevision` to pin the manifest from the first page.
- `handler-intents`: discover authored handler intent before implementation.
- `handler-intent-details`: read one handler by `requirementId`.
- `named-rule-intents`: discover named rules that need implementation.
- `named-rule-intent-details`: read one rule by `requirementId` or its typed `subject` handle, not both.
- `operation-intents`: discover authored command or query intent.
- `operation-intent-details`: read one operation by `authoringKey`.
- `system-intents`: discover authored system intent.
- `system-intent-details`: read one system by `authoringKey`.
- `ordered-productions`: inspect the authored production order.
- `event-sources`: inventory event-source definitions.
- `event-streams`: inventory stream definitions.
- `event-source-details`: read one source by `authoringKey`.
- `event-stream-details`: read one stream by `authoringKey`.
- `command-routes`: inspect authored command routing.
- `event-source-diagnostics`: inspect diagnostics specific to sources, streams and routing.
- `typed-contexts`: inspect typed context descriptors; echo the first page's `descriptorContractRevision` as `expectedDescriptorContractRevision` on continuation.
- `source-map`: locate bound declarations in source.
- `repairs`: discover supported typed diagnostic repairs; pin `expectedRepairEvidenceRevision` when reading against captured repair evidence.
- `repair-intents`: inspect `PLAY0470` routing repair opportunities that need individual destination decisions.
- `executable-model`: page executable model JSON; use `screens: true` only to request screen admission and `expectedAttachmentManifestRevision` to pin the attachments.
- `api-description`: page the HTTP API contract.
- `ui-contract`: page the portable UI contract.
- `capability-manifest`: page the explicit agent allowlist contract.

For intent and event-source views that return a catalog revision, pin it on continuation with `expectedCatalogRevision`. For contract byte pages that return a model revision, send it back as `expectedModelRevision` and keep the same options. Follow detail headers' AST/source pointers to read contents; headers are not full syntax.

## Inspect and recover durable state

`workspace-state` does not repair anything. Use `view` to select:

- `status`: inspect persisted identity state, container identity problems, notes, baseline and recovery; supply `proposalId` to include its state plan and revisions.
- `persisted`: page the exact persisted identity bytes; use the status response's `stateRevision` as `expectedStateRevision`.
- `before`: page the original identity bytes of a `proposalId`; pin the reported before-state revision as `expectedStateRevision`.
- `after`: page candidate identity bytes of a `proposalId`; pin the reported after-state revision as `expectedStateRevision`.

For byte views, use `offset` and `limit` with the returned `nextOffset`. If recovery is pending, use only the reported `operationId` with `recover-workspace` after approval. It rolls back the interrupted write, refuses unexpected external edits and retains uncertain recovery artifacts. Verify state, then reopen before preparing another edit.

## Preview migrations

Use read-only `migrate` with `from` (the source major). Supply `to` only when the diagnostic prescribes a target other than the running compiler. Use `document` to request migrated text for one root-relative `.play` file; the other files provide compilation context but are not migrated in that request. Check the returned reviews and diagnostics before writing anything.
