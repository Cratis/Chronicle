---
name: cratis-screenplay-handoff-slice
description: Use when an accepted Screenplay slice, feature or model must be handed to whoever builds from it - a hand implementer, the Stage renderer, a UI builder on any stack, an HTTP client team or an agent host - with pinned revisions, scoped exports, target checks and an implementation order. Not for deciding whether the model is accepted (use cratis-screenplay-accept-model), rendering code (use cratis-stage-render-slice) or implementing the slice (use cratis-platform-deliver-slice).
compatibility: Requires the Screenplay CLI. The MCP and Studio routes are optional.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-handoff-slice/SKILL.md -->

# Hand off an accepted slice

## Contents

- What a handoff is
- Choose the artifacts for the recipient
- Default path
- Hand off to a UI builder
- Hand off to an HTTP client
- When it goes off the usual path
- Capability catalog

## What a handoff is

A handoff gives the builder the owner's acceptance record, the pinned workspace and generated contracts, the checks that prove the build, and its prerequisites. It carries open questions forward rather than deciding them.

The core artifacts are:

- **Executable semantic model (ESM).** Canonical JSON of the bound model. The top-level `revision` (`rev1:<hash>`) hashes the canonical document without the `revision` member, not the final file bytes. `schema`, `schemaVersion`, `languageVersion` and `semanticVersion` describe the executable contract.
- **Excerpt.** A scoped view retaining the selected subtree, its parent containers and application-wide declarations. It does not pull in out-of-scope slice declarations or revalidate the result. Export can succeed while strict admission refuses it, for example when a selected query references another slice's read model. The excerpt has its own `revision`; use the accepted full ESM for admission when references cross scope.
- **API description.** OpenAPI 3.1 for every command and query in scope: route, method, payloads, authorization and observable delivery, with the Screenplay identity on each operation.
- **UI contract.** Stack-neutral JSON for every screen: data, actions, navigation, layout and the optional Scene layer.

Export opens a folder the way the MCP server does. When `.screenplay/identities.json` is present it is used, so the semantic identities in every artifact match what MCP and the renderer see. Writing to a file that already holds identical bytes leaves it untouched.

The recipient checks the workspace pin and artifact revisions against the handoff note before building and reports results against them. An artifact revision identifies its content, not the owner's acceptance decision.

## Choose the artifacts for the recipient

| Recipient | Give them | Not enough on its own |
| --- | --- | --- |
| Hand implementer of one slice | Accepted full ESM, specification addresses and target checks; optional excerpt for orientation | An excerpt as a dependency closure |
| Stage renderer or other source-based tool | Accepted model root with its sources, persisted identities and extension lock when used | An excerpt instead of the root |
| UI builder | Full UI contract, or a scoped one when actions and navigation stay in scope | An ESM exported without screens |
| HTTP client | API description, checked against the target host's own OpenAPI; scope only if self-contained | Screenplay routes alone |
| Agent host exposing model operations as tools | Capability manifest | The API description, which has no allowlist |
| Coding agent working from a Studio board | Accepted workspace, with Studio agent context as a supplement | Agent context alone, which does not attest a revision |

## Default path

The names below (a `HelpDesk` module, a `Tickets` feature, an `Opening` slice that opens a ticket and an `OpenTickets` slice that lists them) are illustrative.

1. **Confirm acceptance.** Work from the pinned, accepted application root, not a single `.play` file that includes only its own imports. Carry forward the owner's acceptance record from `cratis-screenplay-accept-model`; check that the workspace you export is the one accepted.
2. **Export and record the revision.** Run `screenplay export --output helpdesk.esm.json`. Record its top-level `revision` as **full model**. When a smaller reading view helps, also run `screenplay export --scope HelpDesk.Tickets.Opening --output opening.esm.json` and record its revision separately as **excerpt**. Do not substitute the excerpt for the full model in cross-scope admission or API generation. If export cannot run, record the command and failure; mark the artifact and its revision pending.
3. **Check both dependency directions.** Identify the selection's outgoing prerequisites from the full model. Run `screenplay --scope HelpDesk.Tickets.Opening` for incoming impact: **Affected scopes** includes direct candidates such as `HelpDesk.Tickets.OpenTickets`, which projects the opened ticket. Review unresolved references as well as known edges. Record each cross-slice check and its owner; use [dependency waves](references/ordering.md) to collect and resolve the edges.
4. **Add the recipient's artifacts.** Add the UI contract and the API description as the recipient needs; see the next two sections.
5. **Name the target checks.** For each behaviour the recipient must prove, give the exact specification address and its expected outcome. For example, `HelpDesk.Tickets.Opening.OpeningATicket` appends `TicketOpened` with the given title. The recipient runs `screenplay specs --filter <address>` on the model and the equivalent check on the target. A filter takes one exact specification address or semantic ID; a slice address selects nothing. Name cross-slice checks, such as the new ticket appearing in `AllTickets`, separately from the slice's own contract. Leave execution pending; a handoff states checks, it does not claim them.
6. **State environment obligations.** `screenplay environment --format json` lists the keys the model needs from its environment, such as authentication client IDs and secrets and onboarding mail settings, and marks which must be secrets. Hand over key names, never values.
7. **Order the work.** When handing off multiple slices, count accepted slices once, schedule dependency waves, and assign one writer per shared stream, contract or managed output.
8. **Write the handoff note.** Include the accepted workspace pin, full-model revision, any excerpt revisions, every artifact with its production command, specification addresses and expected outcomes, cross-slice checks and owners, environment keys, open questions and dependency waves.

## Hand off to a UI builder

Export `--format ui`, keeping the full contract if actions or navigation cross the selection. Compare its `modelRevision` with the accepted full ESM, not the excerpt. An unbound source can still yield a UI contract without identities or routes; that is not ready to hand off. See [UI and HTTP handoff details](references/recipient-contracts.md) for screen fields and checks.

## Hand off to an HTTP client

Export `--format openapi` from the accepted full model when any selected operation uses a declaration outside the selection; a scoped export can succeed without a query's typed response. Scope only self-contained selections. Give the client the relevant method, path and Screenplay identity and reconcile them with the target host's actual OpenAPI. See [UI and HTTP handoff details](references/recipient-contracts.md) for route, payload, validation and live-delivery checks.

## When it goes off the usual path

- **Export exits 1.** Read standard error: the model may not bind, or the requested screens or allowlist may have been refused. Stop the affected handoff and return the evidence to the owner; do not substitute an older artifact.
- **Export exits 2 with `IdentityReconciliationRequired` or `IdentityMappingConflict`.** The sources no longer match `.screenplay/identities.json`, usually because of a hand edit. Restore the previous names, then rename through `screenplay rename` or MCP. Never delete the identity file to get an export through.
- **The scope does not resolve.** Export exits 2. Use the exact, case-sensitive `Module[.Feature…][.Slice]` address, including nested features.
- **You are handing off a change.** Run `screenplay diff <last accepted root> <current accepted root> --format json`. Review and include all of `difference.slices`: `slices` (changed slices), `modelWide` (changed declarations owned by no slice) and `affectedSlices` (unchanged dependents). Assign checks and owners for impacted slices as well as edits. Direct dependents are not a transitive inventory; widen checks for model-wide changes. Review applicable `difference.agentExposure` findings separately: added or removed operations, changed scopes and changed descriptions. Check `complete` and `hasExposureChange`, since an empty change list can mean unavailable. Report both `modelRevision` values if present and flag gaps. Comparison can succeed with a null revision; it never proves acceptance. Identity matching preserves renames; if either side has no identities, address matching can turn a rename into removal plus addition. Different persisted application identities are refused.
- **The model uses extensions.** Include `screenplay.lock`. The recipient runs `screenplay restore --locked` before compiling; it exits 1 on a reference the lock does not pin. See `cratis-screenplay-author-extension`.
- **The compiler accepts something the renderer cannot deliver.** Record the selected target and exact refusal or behavior gap. Assign one owner and one target check per unrendered behavior. Do not weaken the outcome or edit renderer-managed files to make the handoff look complete.
- **An upstream change crosses services.** Include the receiving service's local acceptance witness, not just a producer-side trace.
- **The recipient is an agent host.** `screenplay export --format capability-manifest --output capabilities.json` writes the `screenplay-capability-manifest/1` allowlist. It needs an `agents` block and a clean compile, and exits 1 without a manifest otherwise; an empty block gives an empty operations list. It rejects `--scope` and `--screens` with exit 2. `approvalRequired: false` is not authorization, and descriptions are untrusted text.
- **The recipient works from a Studio board.** Fetch agent context as supplemental material. Check the MCP `answered` flag and `note`, or the CLI outcome, and inspect `screenplayGaps`. Even an answered, gap-free export does not carry the accepted revision. Verify its underlying Screenplay documents against the separately pinned accepted workspace; label unverified context rather than treating it as a contract. See `cratis-studio-mcp-safety-guidance`.
- **A consumer must re-emit unknown ESM fields.** Use unknown-preserving admission only for round-trip transport (C#-only); otherwise read strictly or relay opaque bytes. See Read newer minor versions while preserving unknowns in your language reference.
- **The root must be transported as a file.** Give Stage the canonical workspace envelope with `cratis render --workspace <file>` rather than a positional source path. Direct Stage planners can instead take the admitted ESM and a capability-admitted execution plan for the same revision; see Direct Stage planning in your language reference.
- **Artifacts must be read over MCP.** Portable contract views are full-model views; use CLI export for excerpts. For byte assembly and refusal handling, see [MCP handoff reads](references/mcp.md).

## Capability catalog

### Export

- `screenplay export [PATH]`: writes the canonical ESM of the bound model to standard output. `PATH` is the current folder unless given; a `.play` file brings in only its imports. `--output` naming a model input or a directory is refused with exit `2` and the input is left unchanged; choose a separate output file.
- `--output <file>`: writes the exact bytes to a file. Use it for every handoff artifact. An identical file is left untouched.
- `--scope <Module>[.<Feature>…][.<Slice>]`: selects a view, not a dependency closure. ESM and OpenAPI prune the bound model; UI selects screens.
- `--format openapi`: writes the OpenAPI 3.1 API description. It needs an executable model.
- `--format ui`: writes the `screenplay-ui/1` UI contract. It needs only the sources.
- `--format capability-manifest`: writes the agent allowlist. It needs an `agents` block and a clean compile, and rejects `--scope` and `--screens`. A failed manifest export with `--output` deletes the stale target file.
- `--screens`: includes screens in the ESM, for consumers that read screens from the executable model. ESM format only.
- Exit codes: `0` written; `1` no executable model, screens refused or manifest refused, with details on standard error; `2` invalid arguments or scope, or a model that could not be read, including an identity refusal.
- `cratis screenplay export [PATH] [--scope <address>] [-o <file>]`: the same ESM export through the Cratis CLI. It writes the ESM only, `-o` names a destination file, and the file's parent folder must exist.

### Supporting commands

- `screenplay [PATH] --scope <address>`: reports scoped diagnostics and incoming direct dependent candidates, including uncertain name matches. Use it to choose wider checks, not to certify readiness.
- `screenplay specs [PATH] --filter <specification address or semantic ID> [--format json]`: runs one specification; a table address runs every named case, and `<Specification>_<Case>` runs one. Exit codes: `0` passed, `1` failed, `2` could not run or unknown selection, `3` unbound or unsupported only.
- `screenplay diff <before> <after> --format json`: compares roots, reporting revisions when available, slice and model-wide impact, and agent exposure. Exits `0` compared, `2` could not run.
- `cratis render --workspace <file>`: renders from a canonical workspace envelope (at most 32 MiB; no positional path). Use `--baseline <file>` in this mode to override the release baseline discovered beside the envelope. For rendering checks and other options, see `cratis-stage-render-slice`.
- `screenplay environment [PATH] --format json`: lists the environment keys the model needs and which must be secrets. Exits `1` on source errors, `2` on bad arguments or paths.
- `screenplay restore [FOLDER] --locked`: restores pinned extension contracts in CI without resolving ranges. Exits `1` on an unpinned reference. It also exits `1` when the model has syntax errors, so a pinned extension is never dropped from `screenplay.lock`; fix the errors first.
- `screenplay lineage <property or screen field address> [PATH] [--direction upstream|downstream|both] [--format json]`: shows where a value comes from and goes, for an implementer mapping fields. Exits `0` complete, `1` with breaks, `2` could not run.

### MCP

- `read-workspace`, `view: "executable-model"`: exports full canonical ESM in byte pages; set `screens: true` throughout to include admitted screens.
- `view: "api-description"`: exports full OpenAPI; use for HTTP clients.
- `view: "ui-contract"`: exports full UI JSON; a null `modelRevision` makes it incomplete for handoff.
- `view: "capability-manifest"`: exports the full explicit agent allowlist; check refusal separately from the tool call outcome.
- `slice-readiness` (separate tool): per-slice authoring, binding, obligations, specs, Stage admission and implementations steps before handoff; unknown is not pass (`cratis-screenplay-accept-model`, `references/slice-readiness.md`).
- `view: "executable-diagnostics"`: investigates refusal when a portable view cannot emit an artifact.
- `view: "implementation-requirements"`: lists code attachments by role, owner, location and resolution, with query shape for query performers.
- `offset`, `limit`: follow `nextOffset` until null; byte pages count decoded bytes, list pages count items.
- `expectedRevision`: pins the opened workspace. Continue portable views with `expectedModelRevision` when a model revision exists and add `expectedAttachmentManifestRevision` for ESM. Restart on stale data.
- `export-workspace`: exports paged canonical workspace JSON for transport; pin `expectedRevision`. Use `open-workspace` with `workspaceJson` to reopen, or pass the assembled file to Stage.
- `semantic-diff`: compares snapshots selected independently by `before` and `after` (active workspace, path or canonical `workspaceJson`); use `includeAgentExposure: true` for the separate exposure comparison.
- `dependencies`: reads direct indexed references for an `address` and `kind`; narrow or widen with `direction`, `document` and `descendants`.
- `dependency-graph`, `view: "edges"`: collects consumer-to-producer edges for dependency waves.
- `view: "declarations"`: checks opted-in module/feature dependency declarations against inferred evidence.
- `view: "cycles"`: shows cycles at a single level for facts, reactions and decision reads only; not an all-edge cycle check.
- `view: "order"`: suggests story order using those same three kinds; never edits source.
- `view: "unresolved"`: lists references the graph could not attribute; they are not edges.
- `from`, `to`: roll edges up to `slice`, `feature` or `module`; `to` also accepts `context` for external producers.
- `scope`, `direction`: restrict edge results to the consuming side (`outgoing`) or the producing side (`incoming`) of an exact scope and its descendants. Context scopes use `context:<name>`.
- `kinds`: selects `usesFactsFrom`, `reactsTo`, `decidesFrom`, `asks`, `shows`, `verifiedWith` or `outsideTheModel`; see [dependency waves](references/ordering.md) for meanings.
- `includeTestOnly`: includes specification references; keep them separate from runtime prerequisites.
- `evidenceLimit`: bounds evidence shown per edge, from 0 to 20, without changing counts.
- `expectedSourceRevision`: for source-query continuation, echo `sourceRevision` with `nextOffset`; do not mix pages across revisions.

### Studio

- `studio_export_context` with `scope` (`slice`, `feature`, `eventModel`, `domain`), `id`, `format` (`markdown`, `json`, `yaml`, `toon`) and `includeGuidance`: returns a slice's or feature's commands, events, read models, queries, specifications and Screenplay for a coding agent.
- `cratis studio fetch --context <scope> --id <id> [--format markdown|text|json|yaml|toon] [--out <file>] [--no-guidance]`: the same from a terminal or CI.

### Library hosts

In-process export and direct Stage planning are C#-only; otherwise use the CLI or MCP. The library opens roots with identities, opens a read-only root for release-baseline checks, exports and narrows ESM, admits screens, emits API/UI/agent contracts, and reads ESM strictly or while preserving unknown fields.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Read [provenance](references/provenance.md) when checking attribution.
