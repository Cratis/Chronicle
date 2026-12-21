---
name: cratis-screenplay-onboard-workspace
description: Use when starting a Screenplay workspace, connecting its toolchain or MCP clients, exchanging model files with Studio, or migrating retired source forms. Not for editing declarations in an open workspace (use cratis-screenplay-edit-workspace) or approving a finished model (use cratis-screenplay-accept-model).
compatibility: Requires the Screenplay CLI (`screenplay`) or the Cratis CLI (`cratis`). An MCP client is optional.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-onboard-workspace/SKILL.md -->

# Onboard a Screenplay workspace

## Contents

- How a workspace works
- Choose the model root
- Default path: create the application root
- Choose MCP when
- Connect an MCP server
- Create the first document through MCP
- Migrate retired source forms
- Capability catalog
- References

Example names are illustrative. The DSL and tools work on all stacks. See References to embed the compiler or a `.play` editor.

## How a workspace works

- **Folder compilation is the default.** The compiler loads every nested `.play` file as one application. Keep comparison copies and scratch files outside the root. Put the preamble in `application.play`; standalone slice files repeat their module and feature headers because folder names do not place declarations.
- **Choose explicit composition when membership or placement must be controlled.** Compile the entry `.play` file rather than the folder. It loads only files reached by quoted imports; an import inside a module or feature places its declarations there instead of requiring those headers in the imported file. Use the same entry point for compilation, testing and export.
- **`.play` files are the source of truth.** The MCP server also owns a reserved `.screenplay/` folder in the root. Commit `identities.json` (stable declaration identities across renames and moves), `notes.json` (model notes) and `release-baseline.json` (admitted event contracts). `pending.json` and staging or backup files exist only around an interrupted write. Keep them until recovery is verified. Never hand-edit or delete this folder: a malformed or conflicting state file is an error and is never regenerated from names.
- **`screenplay.json` in the root** declares the gate for standalone model checking (`screenplay <path>`) and bundled `cratis screenplay validate`, not standalone `test` or `export`. See `cratis-screenplay-accept-model`.
- **Two compiler distributions.** The standalone `screenplay` tool authors, tests and serves MCP. Verify delivery with the Cratis CLI's bundled compiler as well. They release separately: compare `screenplay version` with `cratis version`, since an older bundled compiler refuses newer constructs. `cratis render` plans and publishes an application for delivery; `cratis run` instead starts a local Stage sandbox to try a model without rendering an application.
- **Paths must be physical.** The root and its ancestors cannot be symlinks. On macOS `/tmp` is a link; use a real folder (`pwd -P` prints its physical path).

## Choose the model root

Reuse an existing root to avoid a second application. Project registrations resolve it in this order:

1. `mcpServers.screenplay.root` in `.cratis/ai.json`: exactly that project-relative folder.
2. `.cratis/screenplay`, when it holds `.play` files.
3. The deepest folder holding every `.play` file that discovery finds. Discovery does not descend into folders whose names start with `.`, build and package output (`bin`, `obj`, `node_modules`, `dist`, `out`, `artifacts`, `packages`), linked folders or folders more than ten levels deep, and finds nothing after visiting more than 50,000 entries. These limits only choose the root. The server then compiles every `.play` file under that root as one application, skipping only `.git`, `.ai-work`, `.screenplay`, `bin`, `obj` and `node_modules`, so files in `dist` or `out` are loaded too and conflicting declarations are reported. It refuses any symbolic link under the root outside those folders, so replace linked `.play` files with real files. Configure `root` to serve one of several unrelated models.
4. When discovery finds no `.play` files, a `Source` or `src` folder that already holds `.screenplay` state. An ordinary code folder is never picked.
5. Otherwise a `Screenplay` folder at the project root, for a new model. The standalone server also falls back to this folder when it resolves a project.

When the bundled server resolves a project (`.cratis/ai.json` present or `--project-root`) without a configured `root`, it checks every folder from the project down to the folder chosen above, both included, for `.screenplay` state (identities or an interrupted write). Only the state folder nearest the project is served, even when it holds just an interrupted write. Startup reports identities in deeper folders and ignores them. To work with one of those folders, start a new `cratis screenplay mcp <folder>` server; `open-workspace` cannot switch a running fixed-root server to it. If any other of those folders holds an interrupted write (`pending.json`), startup fails until that write is recovered. Without `.cratis/ai.json` or `--project-root`, the root is bound at `open-workspace` (see Connect an MCP server).

Done when exactly one root is named and no other `.play` files sit beneath it unintentionally.

## Default path: create the application root

`init` refuses a root containing any `.play` file, even nested or with different extension casing. Reuse an existing root and go to `cratis-screenplay-declare-slice` for new behavior.

1. Run `screenplay version`. If missing, run `dotnet tool install --global Cratis.Screenplay.Tool` (.NET 11 SDK and the global tool folder on `PATH` required). Without .NET, see the Docker commands below or the Cratis CLI MCP path.
2. Run `screenplay init model/` (substitute the chosen root). If `init` is an unknown command, the global tool is older: run `dotnet tool update --global Cratis.Screenplay.Tool` and retry. It creates the folder if needed and writes `application.play` with `reaction batches atomic` and `command reads protected`; see the [preamble](references/smallest-model.md#the-model). Leave these directives unchanged in existing models: changing runtime semantics needs the owner's decision.
3. Run the check printed by `init`: `screenplay --warnaserror <root>`. Expect `1 file(s) compiled - 0 error(s), 0 warning(s)` and exit `0`. Exit `1` means model defects: read the diagnostics. Exit `2` means the check could not run, for example because a path, argument or scope is invalid.
4. Run `screenplay specs <root>`. With no specifications yet, expect `passed: 0 discovered` and exit `0`. Exit `3` means the model did not bind (or execution was unsupported): read the diagnostics before going on. This only proves that the workspace loads. It says nothing about business behaviour.

   With Docker instead, initialize using `docker run --rm -v "<absolute root>:/work" cratis/screenplay init /work`. Mount `/work` read-only (`:ro`) for the two checks: pass `--warnaserror /work` and `specs /work` to `cratis/screenplay`.
5. Commit `application.play`. First run `cratis screenplay guide` for slice syntax; use the [smallest complete model](references/smallest-model.md) otherwise. Declare the agreed slice (`cratis-screenplay-declare-slice`).

If systems reference extensions, run `screenplay restore <root>` before standalone validation, tests or export. Those commands reject unpinned or unrestored contracts.

## Choose MCP when

- an assistant should propose changes that a person reviews byte for byte before anything is written, or
- declaration identities must survive renames and moves, which only the server's `.screenplay/identities.json` tracks.

`apply` and `recover-workspace` are the only writing tools. Apply reviewed changes on request; get separate approval for recovery. Startup has separate filesystem effects.

## Connect an MCP server

The server is the `screenplay` program speaking MCP over stdio. Choose one launch:

- **Native:** command `screenplay`, arguments `mcp` and the absolute model root.
- **Cratis CLI:** command `cratis`, arguments `screenplay`, `mcp` and the absolute root. This uses the CLI's bundled compiler, so no second tool is needed. Use `--project-root <dir>` or `--project-root-env <variable>` to resolve the root as described in Choose the model root.
- **Docker:** `docker run -i --rm -v "<absolute host root>:/model" cratis/screenplay mcp /model`. Run `docker pull cratis/screenplay` first so the first start does not time out. On Linux add `--user "$(id -u):$(id -g)"` before the image so that applied files stay writable. Docker silently creates a missing host folder, which shows up as an empty model, so check the host path first.
- **Project registration:** `cratis ai install` registers the server when the selected profiles include `cratis/screenplay`. In Pi, call `cratis_enable_mcp` with `server: "screenplay"` to make tools available from the next step.
- **Desktop apps:** `cratis screenplay desktop install --clients claude,chatgpt`. Always pass `--clients` when running noninteractively; only an interactive terminal may omit it to pick detected hosts. For ChatGPT, pass `--model-root <existing folder>`. For Claude, name the folder in the conversation. Finish host-owned removal in each host's own UI.

A path passed to `cratis screenplay mcp` overrides `.cratis/ai.json` and must exist; without a path, a configured `root` must exist before startup. Other launches (standalone `screenplay mcp <root>`, a root bound at `open-workspace`, or the bundled server's discovered root) admit a missing physical folder whose parent exists and create it on the first approved write. Standalone `--create-root <dir>` instead creates it at startup. Standalone startup with an existing root configures the editor resolver for that root and can update `screenplay.lock` and the extension cache when `SCREENPLAY_EXTENSION_SOURCE` names a package directory and the model references extensions. Do not assume that a later `open-workspace` restores extensions; restore explicitly if needed.

Without a startup root, the server binds one at `open-workspace`:

1. the `path` argument, if given;
2. otherwise, if the client offers exactly one root, the model folder found in that project, keeping any existing `.screenplay` state root (with several client roots, `path` is required);
3. otherwise, with no client roots, the working folder if it holds `.play` files or `.screenplay`, otherwise `Documents/Screenplay` in the home folder.

Verify the connection by listing the server's tools. Then ask the assistant to confirm the bound root (`/model` under Docker).

The `visualize-model` board is listed only when the server was built with the board and the client advertises the MCP Apps extension (`io.modelcontextprotocol/ui`) when it connects. Claude Desktop and GitHub Copilot in VS Code advertise it; Claude Code, a terminal client, does not, so it receives every authoring tool except the board. If the client lists `mimeTypes` for that extension, the list must include `text/html;profile=mcp-app`. Reinstalling the registration, `--force` or editing it cannot give a client that capability. In such a client, explore the model through text and view the board in an MCP Apps host or the Screenplay VS Code extension. If a client advertises the extension but the board is missing, first check that its `mimeTypes` include that type; only then suspect a server build without the board.

## Create the first document through MCP

1. Call `open-workspace`. For a new model, pass `applicationName: "Greenhouse"`. The default name is the persisted name, or else the root folder's name, so a `Screenplay` root would be named `Screenplay`. Passing a name that differs from a persisted one is refused with `IdentityStateConflict`. Keep `revision` and `catalogRevision`. Check `readiness.state`:
   - `empty`: a valid start.
   - `authored`: an application already exists. Do not initialize another one.
   - `invalid`: fix the existing source first.

   If `rootBindingConflict` is reported, or `workspace-state` shows `recovery.pending`, resolve that before editing.
2. Call `propose-source`, substituting the revisions returned by `open-workspace`. For other document operations or review selectors, use the [workspace request catalog](references/workspace-mcp.md).

   ```json
   {
     "expectedRevision": "<revision>",
     "expectedCatalogRevision": "<catalogRevision>",
     "formatting": "PreserveExactSource",
     "documents": [{"operation":"create-document","stableKey":"application","path":"application.play","source":"reaction batches atomic\ncommand reads protected\n"}]
   }
   ```

   Proceed only on a successful proposal. `SourceParseFailed` returns located diagnostics and no proposal.
3. With the returned `proposalId`, page `read-proposal` with `view: "changes"`. For each changed document with an `afterPath`, call it with `view: "after"` and that `documentId`. Follow `result.content.nextOffset`, decode each `result.content.bytesBase64` chunk, and concatenate the decoded bytes in order. Review those bytes and the `diagnostics` and `executable-diagnostics` views. With read-only access, return the proposal and stop.
4. When the user's request covers the reviewed change, call `apply` with `proposalId`, `expectedRevision` and `expectedCatalogRevision` from the original base. A stale revision means reopen and propose again; never substitute fresh revisions into an old proposal.
5. Reopen, then call `read-workspace` with the reopened `revision` as `expectedRevision`. The document inventory lists `application.play`; `screenplay <root>` compiles it. Put each later declaration in one owning document, such as `Watering/scheduling.play`, restating its module and feature headers for folder compilation.

Opening another root, or reopening the same one, discards outstanding proposals. Re-read revisions before proposing again.

## Migrate retired source forms

Use this when a diagnostic names `screenplay migrate`, including `PLAY0890`–`PLAY0896` and `PLAY0026` on a template `toolbar` slot containing a toolbar or buttons. Migrate the whole physical model folder when forms cross files.

1. Start from a clean tree. Run `screenplay migrate <physical-model-root> --from <source-major> --dry-run --report <file>`. Take the migration arguments from the diagnostic; include its `--to` if supplied. Review per-file changes, decisions and remaining diagnostics in the report. Dry run leaves `.play` files untouched but writes the requested report.
2. Once the preview is understood and the owner agrees to the write, rerun without `--dry-run`:
   - exit `0`: every file migrated and compiles;
   - exit `2`: some items need review (every possible change is written). Resolve each item with the owner, because exit `2` is not completion;
   - exit `1`: the migration could not run (invalid argument, no `.play` files, no step chain between the versions, or a file that could not be rewritten). A failed write stops there and names the files already written; restore them from the clean tree before retrying.
3. Review the diff. Check and test the model using its usual entry point, with `--warnaserror` on the model check. Keep the migration separate from the requested edit.

Report, stop and VS Code details: [migrate details](references/migrate.md).

## Capability catalog

Toolchain and hosting:

- `screenplay version` (or `--version`), `screenplay help`: identify the installed compiler, show usage.
- `dotnet tool install --global Cratis.Screenplay.Tool` / `dotnet tool update --global Cratis.Screenplay.Tool`: install or update the standalone tool (needs the .NET 11 SDK).
- `cratis/screenplay` Docker image: the same program without a local .NET.
- `cratis version`: the Cratis CLI's bundled compiler version.
- `code --install-extension cratis.screenplay`: VS Code board and diagnostics beside the source.
- VS Code User settings `screenplay.repairs.enabled`, `.executable`, `.arguments`, `.modelRoot`: opt into typed repairs, choose the approved bridge executable and launch arguments, and bind one physical root. Workspace-level overrides are refused.
- `screenplay <path>`, `test`, `restore`, `migrate`, `contract` and `cratis screenplay validate`: see References for options and exit codes.
- `screenplay format [<path>...] [--check]`: lay out `.play` source; in CI run `--check` from the model root next to the `--warnaserror` model check.

Server launch and registration:

- `screenplay mcp <root>` / `screenplay mcp --create-root <dir>` / `screenplay mcp`: fixed root, root created at startup, or dynamic binding.
- `cratis screenplay mcp [<path>] | --project-root <dir> | --project-root-env <variable>`: the server hosted by the CLI. With no argument and `.cratis/ai.json` present, it uses the configured root.
- `cratis ai install`: project-local registration when the Screenplay profile is selected.
- `mcpServers.screenplay.enabled: false`: opt out in `.cratis/ai.json`.
- `mcpServers.screenplay.root`: override discovery with a slash-separated project-relative directory such as `models/billing`, without backslashes, `..`, host placeholders or symbolic links. `.` serves the whole project as one model with the bundled CLI server, but the Pi harness rejects it. Set it only here: generated client entries pass just the project folder, and the server reads the root from this file. For an enabled server with at least one supported client registration, a successful `cratis ai install`/`update` creates the folder but no `.play` files; `--dry-run` leaves the project unchanged. When no path is passed, a configured root that does not exist fails server startup, so after changing or moving it run `cratis ai update` or create the folder first.
- `cratis screenplay desktop install|update|status|uninstall`: manage desktop-app integration (see References).

MCP tools used while onboarding: `open-workspace`, `syntax-schema`, `workspace-state`, `propose-source`, `read-proposal`, `discard-proposal`, `apply`, `read-workspace`, `recover-workspace`, `export-workspace`, `migrate`, `recommend-layout` and `expand-layout` (see References). Every other MCP tool (reading, typed edits, renames, specifications, the per-slice `slice-readiness` query, the `visualize-model` board): `cratis-screenplay-edit-workspace`.

Application-root directives (declare each once, in the root document only; a repeat or a non-root placement is an error):

- `reaction batches atomic`: make each reaction production batch all-or-nothing.
- `command reads protected`: admit protected read-model reads in commands. Do not change either execution mode on an existing application without owner agreement.
- `time zone "<id>"`: set a fixed application zone for calendar operands such as `today`.
- `time zone configurable default "<id>"`: let the deployment select the application zone when it must vary.

File directives:

- `domain <Qualified.Name>`: group a file under a business domain; optional, first, and at most once per file.
- `import "<path-or-glob>"`: compose documents when using a file entry point; place it in the intended module or feature to place the imported declarations there.
- `import <Qualified.Contract>`: name an external contract, not a file.
- `import <Qualified.Event> from "<origin>"`: record a public event contract's origin in source. This form does not bind for execution (`PLAY0268`).

## References

- `references/<language>.md`: route by task. To embed the compiler in your own tool, read the reference for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript). To host a `.play` editor in a web page (Monaco), read `references/typescript.md` even when the server is .NET or another stack.
- [Command selection and flags](references/cli.md): read it for standalone and Cratis CLI options, migration versions, delivery commands, desktop integration verbs and VS Code editor defaults.
- [Smallest complete model](references/smallest-model.md): read it for a compiled first-slice example and specs.
- [Workspace request catalog](references/workspace-mcp.md): read it for the arguments, views and paging of each workspace MCP tool.
- [Exchange a model with Studio](references/studio.md): read it before importing into, exporting from or Git-syncing a Studio board.
