---
name: cratis-modeling-trace-existing-behavior
description: Use when an existing application's code, shipped artifacts, captured runtime signals or stored events must yield a candidate event model, or when its code or a running Chronicle namespace must be compared with an accepted model. Not for recovering intent from a recording or a bounded walk of a running system (use cratis-screenplay-recover-intent), settling a disputed business rule (use cratis-modeling-discover-timeline) or designing a change (use cratis-modeling-design-event-model).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/SKILL.md -->

# Trace existing behavior

## Contents

- What tracing produces
- Choose the mode
- How the recovery tools behave
- Default path: trace one journey through the code
- Capability catalog
- Hand-offs

## What tracing produces

Tracing reads what an existing system does and reports it as labelled evidence: candidate slices and business facts, or a comparison with an accepted model. It never decides what the system should do. A recovered draft, a clean conformance check or a matching screenshot is evidence for the model owner, not acceptance.

Keep intake read-only: do not change legacy code, data or an authored model. Use synthetic values. No running target is required; do not inspect production by default.

Label every finding:

| Label | Meaning |
| --- | --- |
| **observed** | A supplied run, capture or stored event actually showed it. |
| **inferred from inspection** | The wired implementation would do it; nothing showed it running. |
| **proposed fact** | Candidate business meaning, kept separate from what the code stores. |
| **unknown** | Not settled; name the check or owner that would settle it. |

A screenshot of a row cannot identify its writer. Static inspection does not show that a request ran. A missing test is not a missing behavior. Names here (a support agent, `OpenTicket`, `TicketOpened`, an Open tickets list) are illustrative.

## Choose the mode

- **Default: reconstruct current behavior.** No accepted baseline exists. Trace journeys as implemented and propose candidate slices separately from the implementation. Do not claim anything changed since an earlier revision.
- **Baseline comparison** when an accepted model or accepted examples exist. Identify the model revision and its acceptance status, the code revision inspected and any included uncommitted changes. Compare the same actor, inputs, address and outcome on each side. If the change range is known, use it to focus, then follow callers and consumers beyond the diff. A difference does not decide which side should change. For ambiguous signals, enforcement points and the comparison table, read [compare evidence](references/compare-evidence.md).
- **Black-box reconstruction** when only shipped artifacts or captured interface evidence exist: read [black-box intake](references/blackbox-intake.md).
- **Tool-assisted recovery** when static reading leaves a gap and the owner proposes a source generator or a runtime capture: read [recovery inputs](references/recovery-inputs.md) before running either.
- **Whole application, or no named journey**: start with [reading lenses](references/reading-lenses.md).
- **A later pass**, and which differences then count: read [resuming a trace](references/resuming-a-trace.md).
- **Incremental replacement**, one slice at a time: read [side-car migration](references/side-car-migration.md).

## How the recovery tools behave

- **Source generation** loads a .NET solution or project through MSBuild with the installed .NET SDK. Packages must already be restored. MSBuild evaluates the project and may write intermediate build files, so run it only on a trusted checkout. It does not start the application or connect to its database or Chronicle. One bundled provider interprets the whole application: Arc, Marten, or Marten with Wolverine (Critter Stack). Auto detection picks the most specific match and reports unrelated matches instead of guessing. It reads only the selection; spec and test projects (`.Specs`, `.Specifications`, `.Tests`, `.Test`, `.IntegrationTests`, `.Specs.AppHost`) are left out.
- **Generation output** is `.play` text, reproducible from the same restored checkout, so a draft can be committed and diffed. Diagnostics carry a code, location and message, and go to standard error. Codes starting `CLI` concern the run (target, restore, build, framework, provider, an ignored option); the provider's own diagnostics name a construct it left out or weakened. Warnings do not fail the run. On an error, standard output gets nothing; an explicit output file still gets the partial draft, unless no source was produced.
- **A draft is partial, and quiet diagnostics are not coverage.** It holds only the framework declarations the provider recognizes, not arbitrary handler logic, and says nothing about projects outside the selection. A construct missing from a draft is a model limit, not evidence that the system lacks it. Reconcile the draft against the code and tests you inspected.
- **Source conformance** runs the same extraction in memory. It compares the authored model (before) with the recovered one (after) by exact kind and address, so a rename or move reads as a removal plus an addition. It does not run specifications or read opaque code bodies, so a clean result is not behavioral equivalence.
- **Namespace conformance** reads one Chronicle event store, namespace and event sequence. It captures the tail first, reads the event type registry and the observers, then reads event metadata only, never payloads. Each event is attributed through its causation chain to the innermost command or reactor. Projections and reducers come back as Unknown. It never replays observers, appends events or changes the model.
- **Model diff and lineage** read models, not code. Diff matches declarations by persisted identity when both sides carry identities of the same application, and by exact address when either side has none (a rename then reads as removal plus addition). It refuses, rather than falling back, when the sides carry identities of different applications. Lineage shows where one value comes from and where it goes within a model.
- **Runtime capture (Prologue)** records metadata only: which tables and columns changed per transaction, the method, path (with query string) and status of state-changing HTTP requests, and telemetry names with values only for allowlisted attributes. Its database scope is wide: SQL Server capture covers every user table with a primary key unless `tables` lists them, and PostgreSQL capture publishes all tables unless a publication already exists under the configured name. Interpretation reads every capture file in its folder, whatever the Prologue ID. Database transactions carry no trace identifiers, so they join HTTP commands by time window and the association is provisional. Interpretation applies deterministic heuristics. An optional language model refines names and, in an interactive terminal, asks questions.
- **An embedded event-model explorer** shows the model recovered from the source the host was built from. It does not read stored events or live data.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Source generation and source conformance read .NET code only; on other stacks, trace by reading the code, and treat any model export or explorer the SDK provides as inferred from inspection.

## Default path: trace one journey through the code

Let the user choose one journey with a start and a visible result, such as a support agent opening a ticket and finding it in the Open tickets list.

1. **Entry.** Start with the actor or trigger and the request contract. Follow the real entry point through validation and authorization to the deciding handler. Trace one success and one meaningful refusal. If no refusal is known, mark that branch unknown rather than inventing a rule.
2. **Decision and write.** Identify whose state changes and what the handler returns, writes or appends. For an event, separate the addressed event source from the payload. If the handler updates a row, say so: a proposed fact is not an event the system emitted.
3. **Read.** Follow the write to the reader. For a projection, trace the row key and each displayed value, then follow the query to the visible result. Read existing specifications only for the paths they actually exercise.
4. **Record.** Write one row per finding with its label, its locator (symbol, request, frame or document section) and the candidate slice it supports, such as `OpenTicket` producing `TicketOpened`.
5. **Ask.** Take one batch of unresolved questions to the requester or their named decision owner. If asked to proceed provisionally, state which outcomes remain unaccepted.

For a whole-application candidate on a trusted, restored .NET checkout, generate a draft into its own folder beside the journey traces: `cratis screenplay generate <solution-or-project> --file <draft-folder>/<Name>.play`. Sort the diagnostics: fix `CLI` blockers and configuration warnings (`CLI0014` means an option was ignored) as run problems, and record each provider diagnostic as a **not expressible** loss. Only if a draft was written, run `cratis screenplay validate <draft-folder> --executable`. Then reconcile the draft with the traced journeys as [recovery inputs](references/recovery-inputs.md) describes. Never write a draft over a hand-authored model.

Stay within the authorized system and material. A reconstruction from public material is plausible, not proof of the private workflow. Inspect statically before proposing a run; a live write needs separate approval for the target and the action. Do not bypass access controls to fill an evidence gap.

## Capability catalog

Commands are in the Cratis CLI unless marked as the standalone Screenplay tool (`screenplay`), Studio or a Screenplay MCP tool.

### Recover a draft from source: `cratis screenplay generate [PATH]`

- `PATH`: a solution (`.slnx`, `.sln`, `.slnf`), a project (`.csproj`) or a folder. When omitted or a folder, the CLI searches that folder and then each parent, preferring `.slnx`, `.sln`, `.slnf`, then `.csproj`. Use a `.slnf` to pick one application in a repository with several. A `.csproj` selects that project and its transitive project references.
- `--file <FILE>`: write the draft to a file, even when generation reports errors; an existing file is overwritten. Without it, the document goes to standard output.
- `--provider auto|arc|marten|critter-stack`: choose when unrelated providers match, or pin for reproducible CI. It selects a provider but does not isolate that provider's adapters.
- `--framework <TFM>`: required when any application project targets several frameworks.
- `--domain <NAME>`: name the domain when the assembly, root namespace or solution name would be wrong.
- `--module <NAME>`: place every feature in one named module.
- `--skip-segments <COUNT>`: drop leading namespace segments when inferring features and slices.
- `--modules-from-namespace-roots`: Arc only. Name each feature's module after the outermost remaining namespace segment; pair it with `--skip-segments` when every slice shares one root.
- `--feature-root <PATH>`: Marten and Critter Stack only. Derive placement beneath a project-relative folder.
- `--authoring-only-constructs`: Arc only. Also recover operations with their external systems, event-source and stream routes, and reads and requirements, for review. The draft then has no executable model.
- `-o json` or `-o json-compact`: standard error becomes one JSON object with source provenance and diagnostics.
- `CLI` refusals and warnings: see Recover from source in [recovery inputs](references/recovery-inputs.md).
- A framework no provider reads: write a source adapter (SDK-specific; see the language reference).

### Check source against an accepted model: `cratis screenplay conform <MODEL_ROOT>`

- `MODEL_ROOT`: the root `.play` file with its imports, or a folder holding one application. There is no upward discovery.
- `--project <PATH>`: the solution, project or folder to extract. Without it, discovery works as for generation.
- `--domain <NAME>`: override the recovered domain, which otherwise follows the authored one so the applications line up.
- Shared generation options: `--provider`, `--framework`, `--feature-root`, `--module`, `--skip-segments`, `--modules-from-namespace-roots` and `--authoring-only-constructs`. Pass the ones that reproduce the authored module, feature and slice placement; otherwise declarations read as missing. Nothing is written, so there is no `--file`.
- Findings: `MissingFromModel` (in code only, blocking); `NotRealizedInCode` (in the model only, not blocking); `ShapeMismatch` (blocking for event property, generation contract and other member changes, but not for an authored member extraction did not recover); informational specification and metadata changes; a `sameNameCounterpart` hint for a likely rename.
- `-o json`: `verdict` (`clean`, `defects-found` or `incomplete`), counts, findings, `notCompared`, `gaps` and provenance.
- Exit codes: `0`: no blocking finding and no gap that prevented looking; `1`: a blocking finding; `2`: the model or project could not be resolved, extraction or comparison failed, or coverage gaps prevented looking.

### Check a running namespace against an accepted model: `cratis screenplay conform-namespace <MODEL_ROOT>`

- `--server <CONNECTION_STRING>`: the Chronicle server, unless the active context sets it.
- `-e, --event-store <NAME>` and `-n, --namespace <NAME>`: required, or taken from the active context. Names must match exactly; none is defaulted or case-corrected.
- `--sequence <ID>`: observe a sequence other than the event log.
- `--from <NUMBER>` and `--to <NUMBER>`: bound the examined range. Starting after the first event gives partial coverage.
- `--max-events <COUNT>`: cap the examined events; the rest is reported as unexamined, not as an error.
- `--fail-on-drift`: for CI, exit `7` on known drift and `8` when the result is inconclusive.
- Output: verdict `drift`, `no-drift` or `inconclusive`, every finding and every limit stated as not established. `-o json` writes the observation report; `-o quiet` prints only the verdict.
- Exit codes: `0` ran (drift alone does not fail without `--fail-on-drift`); `5` invalid model, selection or bounds; `2` server unreachable; `3` a read was refused or failed; `4` not authorized; `8` also when the scan is interrupted.

### Compare, follow and run models

- `cratis screenplay diff <BEFORE> <AFTER>`: compare two `.play` files or model folders, such as a recovered draft and the accepted model. Add `--format json` for a structured difference. Exit `0` whenever it compared, even with differences; `2` for an unreadable input or incompatible identities. The standalone `screenplay diff` is the same.
- MCP `semantic-diff`: the same comparison without opening a workspace. Each side is the active workspace, a model folder or registered Git worktree path, or a complete exported workspace snapshot; Git refs are not resolved. It refuses incompatible identities as `IncompatibleRevisions`, pages its results, and adds a per-slice summary of changes and dependants.
- `screenplay lineage <ADDRESS> [<file.play|folder>]`: standalone tool. Follow a command, event or read-model property, or a screen field, upstream and downstream. Narrow with `--direction upstream|downstream|both`; add `--format json` for every hop. Exit `0` is a complete trace, `1` has breaks, `2` could not run. The MCP `trace-lineage` tool pages the same tree.
- `cratis screenplay validate [PATH]`: compile a root `.play` with its imports, or every `.play` beneath a folder as one application (so keep a draft in its own folder), and list every compiler diagnostic. Add `--executable` before hand-off to require binding into an executable model; an `--authoring-only-constructs` draft cannot bind. Completeness checks, warnings as errors, scope, open questions, target admission and the `screenplay.json` gate are in [draft checks](references/draft-checks.md).
- `cratis run [PATH]`: boot a draft `.play` file or folder in a throwaway local Stage sandbox (needs Docker) to exercise it with synthetic data. Engine, seed data, Stage configuration, ports and lifecycle switches are in [draft checks](references/draft-checks.md).

### Capture a running system: Prologue

- `cratis prologue start [--file <PATH>]`: an interactive wizard that writes `cratis-prologue.json` (sources, services, output) and prints the extractor container command. It refuses without an interactive terminal or with `--yes`; write the file by hand instead.
- `cratis-prologue.json` settings: capture sources (SQL Server Change Data Capture, PostgreSQL logical replication, HTTP through a reverse proxy for `POST`, `PUT` and `DELETE`, OpenTelemetry through an OTLP proxy), output (`Api` to a Receiver or `Json` rolling `.jsonl` files), the correlation window, named `services` (each becomes its own module), `${secret:<name>}` placeholders and optional `llm` refinement. Each setting, its real scope, approvals and DBA cleanup are in [recovery inputs](references/recovery-inputs.md).
- `prologue.shadowing`: mirror chosen legacy commands to a rebuilt system and report decision parity before cutover; read [side-car migration](references/side-car-migration.md).
- `cratis prologue interpret [PATH]`: turn the captures in one folder (by default the configured JSON output folder) into `<SystemName>.play` in the current directory, or the `--file <FILE>` you name; either way an existing file is overwritten. Options: `--service <NAME>` (one service only), `--prologue-id <ID>` (stamps the captures; it does not filter them) and `--no-llm` (heuristics only; no evidence is sent to a model). First run the preflight in recovery inputs: files for every enabled source, route and status coverage, and correlation.
- Studio **Prologues** (**Start Prologue** adds one). For rolling-file output, first **Import results**: select the capture `.jsonl` files, which moves the Prologue from Recording to Ready for extraction. Then **Start extracting**, and **Answer questions** while it waits for answers. Once Extracted, **Download Screenplay**, or **Resume import** if bringing the extracted model into the event model stopped part-way; neither runs extraction again.
- Prologue Workbench, served by the Receiver: Systems, Discover (agents read the code through configured AI providers, a disclosure that needs owner approval), Capture, Explore, Events, Model (download the `.play`; slices with open suggestions are marked `Draft: not yet accepted.`) and Rebuild. Discover, Capture and Rebuild are optional, but one evidence step stays on.

### Browse, import and annotate

- Studio **Project options → Import**: add a Screenplay file, folder or ZIP (with a compile preview), an Event Modeling JSON document or a Miro board to the open event model.
- `cratis arc commands list` and `cratis arc queries list` with `--url <URL>`: list the commands and queries a running, trusted Arc application registers, with routes, from its discovery catalogs. Registration does not show that a route is called; never open protected catalogs to run them.
- Embedded event-model explorer at `/.cratis/event-model/`, where your language reference says the SDK serves it: browse the model recovered at build time.
- Model notes, through the MCP `list-model-notes` and `propose-model-notes` tools: anchor questions, tasks, review notes and issue links to a draft without changing its behavior (see `cratis-screenplay-edit-workspace`).
- Stored events and observer state: see `cratis-chronicle-cli-operations` or `cratis-chronicle-mcp-inspection` (profile `cratis/cli` or `cratis/chronicle/mcp`).

## Hand-offs

- Take disputed or unobserved intent to [timeline discovery](../cratis-modeling-discover-timeline/SKILL.md).
- Take confirmed changes to [slice design](../cratis-modeling-design-event-model/SKILL.md).
- A recording or bounded walk of a live system: `cratis-screenplay-recover-intent` (profile `cratis/screenplay`).

Read [provenance](references/provenance.md) when checking attribution.
- To accept a recovered or compared model, use `cratis-screenplay-accept-model`.

Neither passing examples nor your judgment grant acceptance, and an agreed example is not authorization to execute.
