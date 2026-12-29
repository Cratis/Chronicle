<!-- cratis-ai-managed: skills/cratis-screenplay-onboard-workspace/references/cli.md -->
# Screenplay command selection

## Contents

- Commands
- Desktop integration
- VS Code extension

Every command of the standalone `screenplay` tool, with the skill that teaches it. Where a path is optional, it defaults to the current folder. A folder compiles as one application. A file compiles with the documents it imports.

## Commands

Compile the root first, then run the specifications. A successful compile does not prove executable binding or target admission.

- **Initialize a new model:** `screenplay init [<folder>]`. Omit the folder to use the current directory. There is no `--name` option. It writes `application.play` and prints the next check, `screenplay --warnaserror <folder>`. It refuses (exit `1`) if any `.play` source already exists under the folder; invalid arguments exit `2`. See the default path in this skill.
- **Compile and gate the model:** `screenplay [<file.play|folder>]`. Exit `0` means clean, `1` means model defects, `2` means the check could not run. Taught by `cratis-screenplay-accept-model`.
  - `--scope <address>`: focus findings on a module, feature or slice without changing which application is loaded.
  - `--check <name>[,<name>]`: select completeness checks; repeat to combine selections or use `all` to select every check.
  - `--open-questions report|fail`: include open model questions in reporting or make them block the gate.
  - `--warnaserror`: fail on warnings when the acceptance policy requires it.
  - `--no-color`: suppress terminal coloring for captured text.
  - `--format text|json`: choose JSON for programmatic diagnostics.
  - `--print-gate`: print effective settings and their sources in text without compiling.
  - `--no-gate-file`: ignore even a refused `screenplay.json`; explicitly carry forward the checks needed for the run.
- **Run specifications without external services:** `screenplay specs [<file.play|folder>]`. Taught by `cratis-screenplay-accept-model`.
  - `--filter <specification-address-or-id>`: select by exact case-sensitive specification, table or derived case address, or by a printed semantic ID.
  - `--format text|json`: choose JSON for programmatic specification results.
- **Serve workspace tools over stdio:** `screenplay mcp [<root-directory>]`. Omit the root to bind on open; `--create-root <directory>` instead creates a folder at startup. Standalone startup with a configured root and extension package source can write lock/cache files. See Connect an MCP server in this skill.
- **Pin and restore extension contracts:** `screenplay restore [<folder>]`. Restore before normal standalone model compilation. Taught by `cratis-screenplay-author-extension` (profile `cratis/screenplay`).
  - `--locked`: refuse missing pins instead of selecting packages; use in CI to enforce the committed lock. Do not combine with `--update`.
  - `--update`: resolve already-pinned references again when intentionally refreshing the lock.
  - `--source <directory>`: choose a package directory instead of `SCREENPLAY_EXTENSION_SOURCE`.
  - `--vendor`: copy restored extension contracts into the model's vendor cache for distribution.
- **Move source forward across retired forms:** `screenplay migrate <file.play|folder>`.
  - `--from <source-major>`: required, because a file does not record the version it was written for. Only the major counts: `5`, `5.11` and `v5.11.0` all mean 5. No step starts before 5, so a model written for Screenplay 4 or earlier uses `--from 5`; `--from 4` is refused.
  - `--to <target-major>`: defaults to the language major the installed compiler reads, which is not the tool's package version (`screenplay --version`); select the target explicitly only when required by the migration. Migrations only move forward: a `--to` below `--from` is refused.
  - `--dry-run`: compute changes without rewriting the model.
  - `--report <file>`: write the reviewable report, including during a dry run.
- **Lay out source:** `screenplay format [<file|folder>...] [--check]` defaults to `.`; folders include nested `.play` files. It changes only whitespace: it uses two-space indentation, trims trailing whitespace, reduces consecutive blank lines to one, and aligns adjacent fields, assignments, `concept` declarations and validation messages. Fenced content stays untouched. It prints each path it rewrites. It refuses a file that does not parse or whose tokens, comments or syntax would change, and still checks the other files. `--check` writes nothing and lists the paths that would change. It exits `0` if everything is formatted and `1` if any file would change or was refused. With or without `--check`, invalid arguments or a folder without `.play` files exit `2`. In CI, run `screenplay format --check` from the model root next to `screenplay <root> --warnaserror`.
- **Inspect the language and tool contract:** `screenplay contract`; `--output <path>` writes it to a file for tooling.
- **Report declared processing purposes and data:** `screenplay report processing [<file.play|folder>]`. Taught by `cratis-screenplay-declare-slice`.
  - `--format json|markdown|csv`: select the document or data format needed by the recipient.
  - `--controller-name <name>`: record the data controller's identity; it is not inferred.
  - `--controller-contact <contact>`: record contact details; they are not inferred.
- **List environment keys without their values:** `screenplay environment [<file.play|folder>]`; choose `--format json` for automation rather than text. Taught by `cratis-screenplay-authentication-and-onboarding` (profile `cratis/screenplay`).
- **Record reviewed event contracts as released:** `screenplay baseline admit <root>`. Taught by `cratis-screenplay-accept-model`.
  - `--release <label>`: label the admission for release traceability.
  - `--from-esm <file>`: admit contracts from the reviewed delivery artifact instead of recompiling the root.
- **Compare current events with released contracts:** `screenplay baseline check <root>`. Taught by `cratis-screenplay-accept-model`.
- **Write executable, API, UI or agent contracts:** `screenplay export [<file.play|folder>]`. Taught by `cratis-screenplay-handoff-slice` (profile `cratis/screenplay`).
  - `--format esm|openapi|ui|capability-manifest`: select the executable semantic model, API description, portable UI contract or agent allowlist manifest.
  - `--scope <address>`: export a module, feature or slice with its required closure when the format supports scope.
  - `--output <path>`: write the artifact instead of printing it.
  - `--screens`: require screen admission in an executable semantic model export.
- **Compare two model revisions:** `screenplay diff <before> <after>`; use `--format json` for machine-readable findings. Taught by `cratis-screenplay-accept-model`.
- **Rename and keep the declaration's identity:** `screenplay rename <address> <new-name> [<folder>]`; use `--kind <kind>` to disambiguate the declaration. Taught by `cratis-screenplay-edit-workspace`. `rename` refuses a system or ability address; edit the declaration and its `invokes <System>.<Ability>` lines together. An `invokes` line does not block other renames.
- **Trace a property's dependencies:** `screenplay lineage <address> [<file.play|folder>]`. Taught by `cratis-screenplay-accept-model`.
  - `--direction upstream|downstream|both`: select origins, dependents or both.
  - `--format text|json`: choose JSON for tooling.
- **Show usage:** `screenplay help` (or `--help`, `-h`).
- **Identify the installed compiler:** `screenplay version` (or `--version`). The Cratis CLI bundles its own compiler and releases separately, so it can lag: a construct the standalone tool accepts is refused by an older bundled compiler, renderer and `cratis run` container until a CLI release bundles it. Compare with `cratis version`.

The Cratis CLI has its own commands for its bundled compiler. Stage delivery uses these, and their admission checks are separate from the standalone tool's:

- `cratis screenplay validate [<path>]`: check with the bundled compiler. Exit `0` valid, `1` invalid input or gate, `5` validation failed. Taught by `cratis-screenplay-accept-model`.
  - `--executable`: check binding for the whole model; do not combine with `--scope`, even a scope inherited from `screenplay.json`.
  - `--target cratis`: with `--executable`, run Stage target admission in memory without rendering files.
  - `--name <name>`: override the application name used in target admission.
  - `--no-render-admission`: explicitly check binding without target admission.
  - `--scope <address>`: report source diagnostics for a module, feature or slice and its direct dependents.
  - `--warnings-as-errors` / `--warnaserror`: fail on compiler and completeness warnings.
  - `--check <selection>`: choose structural completeness checks, repeat or comma-separate to combine.
  - `--open-questions report|fail`: report questions or make open ones block validation.
  - `--print-gate`: inspect effective settings and their sources before compiling.
  - `--no-gate-file`: check without `screenplay.json`; carry needed gate settings as flags.
- `cratis render`: plan and safely publish an application. Taught by `cratis-stage-render-slice` (profile `cratis/stage`).
- `cratis run [<path>]`: exercise the model through a live API and Chronicle Workbench before delivery. Requires Docker; the sandbox mounts the model read-only and uses an in-memory store that is discarded on exit.
- `cratis screenplay mcp [<path>]`: serve a physical model root; for project registration choose `--project-root <dir>` for a fixed project or `--project-root-env <variable>` if the host supplies the project path.
- `cratis screenplay baseline admit|check`, `diff`, `rename`: use the bundled compiler for baseline, comparison and rename workflows.
- `cratis screenplay export [<path>]`: export the bundled compiler's executable semantic model. Use standalone `screenplay export` for `--screens` or another contract format.
  - `--scope <address>`: restrict the export to a module, feature or slice.
  - `-o` / `--output <path>`: write to a file instead of stdout.
- `cratis screenplay generate`: recover a draft from source, not observed behavior. Use `cratis-modeling-trace-existing-behavior`.
- `cratis screenplay conform`: compare source extraction with the authored model; use `cratis-modeling-trace-existing-behavior`.
- `cratis screenplay conform-namespace <model-root>`: compare the accepted model with evidence from one Chronicle event store, namespace and sequence. Read-only; no payloads, replay or proof of correctness. Use this as an operational conformance check, not model acceptance. For evidence bounded to a recording's known sequence range, use `cratis-screenplay-recover-intent` (profile `cratis/screenplay`).
  - `-e` / `--event-store` and `-n` / `--namespace`: select the store and namespace unless already set in the CLI context.
  - `--sequence`: select a sequence other than the event log.
  - `--from`, `--to`: bound the examined sequence numbers to the evidence window; limited coverage can be inconclusive.
  - `--max-events`: cap read cost; a truncated scan is partial.
  - `--fail-on-drift`: fail on known drift (exit `7`) or inconclusive coverage (exit `8`).

## Desktop integration

Use the `cratis screenplay desktop` branch for user-level integration; the matching verbs also work under `cratis screenplay mcp`. Prefix a model folder named like a verb with `./` when launching the server by path.

- `install` and `update`: `--clients claude,chatgpt` selects clients; `--model-root <dir>` registers an existing physical folder for ChatGPT; `--dry-run` previews the install or update. For Claude, name the folder in the conversation after approving the extension in the app.
- `status`: `--clients` selects clients. Inspect registration or handoff and update availability; verify the integration is enabled in the host itself.
- `uninstall`: `--clients` selects clients; `--dry-run` previews removal. Remove or disable the host-owned extension or plugin in the app as well.

## VS Code extension

For `.play` files, the extension (`cratis.screenplay`) changes two editor defaults, so that suggestions come from the Screenplay language service:

- **GitHub Copilot inline suggestions are off.** To bring them back, add `"github.copilot.enable": { "screenplay": true }` to the VS Code settings.
- **Word-based suggestions are off.**

**Format Document** applies the same layout as `screenplay format`. To format on save, add `"[screenplay]": { "editor.formatOnSave": true }` to the VS Code settings. The formatter leaves out any edit it cannot verify and shows why in the status bar.

In Restricted Mode (an untrusted workspace), the board and local language assistance still work. Typed repairs never run: they need workspace trust and explicit User settings. Until the workspace is trusted, VS Code also ignores workspace overrides of `screenplay.sourceRoot`, the `screenplay.repairs.*` settings and `screenplay.verdicts.onSave`. A source-root override can point outside the workspace, so review it before granting trust.
