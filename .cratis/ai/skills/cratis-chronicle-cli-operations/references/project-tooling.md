<!-- cratis-ai-managed: skills/cratis-chronicle-cli-operations/references/project-tooling.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# CLI upgrades, templates and managed AI installation

## Contents

- Inspect the upgrade, not a remembered bundle
- `cratis new` in CI and scripts
- Managed AI installation and MCP
- Deterministic AI checks versus harness behavior

This complements live-store operations; it does not grant permission to install
servers, change a repository or run quota-consuming agent sessions. For installing
the CLI, selecting the server and signing in, see [setup and target](setup-and-target.md).

## Inspect the upgrade, not a remembered bundle

Read the embedded release notes offline:

```bash
cratis release-notes --since <version> -o json
cratis release-notes --version <version>
```

`cratis update` displays the skipped releases after its update results.
`cratis new` uses the template set cached at `~/.cratis/templates`:
first use downloads from NuGet; offline use can reuse a complete cached set.
`cratis new cratis --language csharp --version <version>` selects a template version for one run without replacing the installed choice.
`cratis update` refreshes
compatible templates without downgrading or failing the CLI update when refresh
fails; `--no-templates` skips it. CLI and template versions are separate. Do not
silently enable scaffold scripts; preserve the template's `--allow-scripts`
choice. Multi-service orchestration still needs explicit per-store settings.

What `cratis update` changes beyond the CLI and the templates, and what it leaves alone:

- **Container images.** It pulls a newer Stage image or builder image only for a
  supported repository that already has an image with a numeric version tag on
  the machine, wherever that image came from. A repository with no local image,
  or with no tag that parses as a numeric version, is skipped.
- **Installation method.** The running .NET global tool installation and a
  detected Homebrew installation on macOS are updated by the command itself; a
  .NET local tool is not. Only the .NET global tool updates
  itself to a specified `--version <version>`; on a detected macOS Homebrew
  installation it exits 5 and updates nothing. Any other native installation,
  including a Homebrew installation on Linux, is not updated: the command only
  prints how to update it. For WinGet and Chocolatey that printed `winget
  upgrade`/`choco upgrade` command carries the normalized `--version` for you to
  run yourself, and a version that does not parse exits 5 before anything
  runs; other native methods ignore `--version`. It still attempts the image and template refreshes, reports `updated: false`
  in `-o json`, and exits 0. Exit 0
  therefore does not prove a newer CLI, and on the automatic paths `updated` can
  reflect the expected version rather than a verified one. Confirm with
  `cratis version` from the executable you intend to use.
- **Existing applications.** Newer templates change the default set that the
  next `cratis new` uses. When `cratis new` acquires a template package, its
  `--version` overrides that pin for one run; `--template-path` uses the local
  package and bypasses package selection altogether. `--version '*'` is not
  "latest": see the next section. Newer templates never change an application
  that is already scaffolded.
- **Installed AI guidance.** It does not touch a Cratis-managed AI corpus
  installation in a repository. Run `cratis ai update` from each directory that
  contains `.cratis/ai.json`; it does not search parent directories, so from a
  subdirectory, or without that file, the command fails and asks for
  `cratis ai install`. What `cratis init` wrote is not such an installation.

## `cratis new` in CI and scripts

Creating an application is owned by `cratis-platform-start-application`; this
section holds what an unattended run must get right.

```bash
cratis new cratis --language csharp -n <Name> -o <directory> \
  --version <version> --allow-scripts yes --no-prompts --format json
```

- **Pin the template version.** Pass an exact `--version` for a reproducible
  job. `--version '*'` selects the newest stable template package already in the
  local template cache and does not contact the feed; the feed is asked only
  when no stable version is cached. On a runner with a restored or shared cache
  it therefore keeps returning an old version. Run `cratis update` first when
  the job must move to a newer set, then record the version it used. Quote `*`
  so the shell does not expand it.
- **`-o` is the output directory on this command**, not the output format as
  elsewhere in the CLI. `--format json` selects the JSON result. Creation prints
  the same human-readable summary for `table` (the default) and `plain`, with
  no tab-separated form: a script reads the result with `--format json` only.
- **Pass `--no-prompts`** so the run takes given values and defaults whatever
  the terminal state, and name `--language`: without a template and a language
  the command is the wizard, which cannot run unattended.
- **Choose the script policy.** Frontend dependencies are installed by a script
  step, and `--allow-scripts` defaults to `no`, which declines it. `prompt` is
  an error without a terminal.
- **Exit 0 does not prove every step ran.** A declined script, a step that
  could not be performed and a failed step the template marks
  `continueOnError` all leave the exit code at 0. Exit 1 means a post-action
  the template does not mark `continueOnError` ended `failed` or `unknown`: the
  files are written, so read the result before retrying. Exit 2 means nothing
  was created (unknown template, template acquisition, an invalid manifest or
  template parameters). Exit 5 means an option value was rejected before
  anything ran: a missing or unsupported `--language`, an invalid
  `--database`, `--format` or `--allow-scripts` value, or `--template-path`
  combined with `--package`. Read `postActions` in the JSON: each entry has `description`,
  `outcome`, `message`, `instructions` and `continueOnError`. Accept
  `succeeded`, `skipped` (its condition was false, or the run was a dry run:
  check the top-level `dryRun` before treating the scaffold as written) and
  `displayed`; treat
  `denied`, `notperformed`, `failed` and `unknown` as work the job still has to
  do or report. `aiUpdate.status` (`updated`, `skipped`, `conflicts` or
  `failed`) never changes the exit code: check it too. Then inspect the
  generated project for a floating package version before building on it
  (`cratis-platform-upgrade-application`).

For `cratis render` / `run`, use the `cratis-stage-render-slice` skill. The bundled renderer determines support;
a CLI upgrade can change admission, generated output and the default container
without changing the model. Never infer support from the ESM version alone or
edit generated output to force a match.

## Managed AI installation and MCP

`cratis ai install` records the selected profiles, harnesses and languages in
`.cratis/ai.json`. `cratis ai update` re-applies that selection; its own options
are only `--source`, `--force`, `--dry-run` and `--accept-moved-tags` (global
options such as `--output` still apply). Run `install` again to change the selection.
When stdin is redirected, install cannot prompt: pass `--profiles` and
`--harnesses` (`--languages` is optional), or it exits 5 and downloads nothing.
A CI job or agent session whose stdin is still a terminal can reach a prompt, so
redirect stdin for unattended runs.

```bash
cratis ai install --profiles <profile> --harnesses claude,copilot </dev/null
cratis ai update --dry-run
```

Both commands take whatever the corpus source currently holds; the installed
revision does not pin later runs. Only a configured plugin whose tag moved stops
them, before any write, until you review it and pass `--accept-moved-tags`. To reproduce a reviewed revision, pass
`--source <local Cratis/AI checkout>` or set `CRATIS_AI_SOURCE`, and use a fresh
checkout of the reviewed revision on every run. The CLI reads the corpus files
that match its layout and your selection from the working tree, not from a
recorded commit, so eligible untracked or ignored files are included and a clean
`git status` is not enough.

When the corpus supplies them, install and update also link command and file guards
for the selected harness: `.codex/hooks.json`, `.github/hooks/cratis-ai.json`
(Copilot CLI), `.cursor/hooks.json` and `.opencode/plugins/cratis-ai.js`. A file your
repository already owns at that path is kept, and the CLI warns that the guards are
not active; read that warning before you rely on them. Codex and Copilot CLI load the
hooks only after you trust them or the folder; Codex asks again when an update adds a hook.
No guard checks files that an MCP tool writes. The Copilot, Cursor and OpenCode guards are
not enforced on Windows. The guards prevent mistakes and are not a security boundary. `.cratis/ai/hooks/README.md` lists what each harness checks.

`.pi/agents` links to Pi-native corpus adapters when available. Do not
hand-edit generated adapters to restore missing tools; update the CLI/corpus.

Profile-selected servers in the corpus's `mcp-servers.json` are registered by `cratis ai install` / `update` in Claude Code, Copilot, Cursor,
Codex and OpenCode. Installation registers configuration; it does not start the
servers. Deselecting/uninstalling removes only unchanged owned entries. Foreign
or modified entries remain conflicts, even with force. Resolve a conflict by
intentionally renaming/removing your entry or disabling that server with
`mcpServers.<id>.enabled = false` in the project configuration; do not overwrite
it speculatively. In Pi, the native extension registers a selected server's tools on
demand: the model calls `cratis_enable_mcp` with the server id and the tools appear from
the next step. `mcpServers.<id>.eager = true` (Pi only, boolean) registers them at
session start instead. An invalid selected descriptor is reported
and skipped; successful guidance installation does not prove MCP availability.
Installing a server does not authorize its tools or commands.

## Deterministic AI checks versus harness behavior

Opt in with `cratis ai test`. Each fixture × harness uses a
fresh temporary workspace with the fixture's selected profiles/languages; the
invoking repository is unchanged. It is **not** a security sandbox: fixture
commands and harnesses still have host tools/authentication. Trust the source,
request the intended session/budget, and keep transcripts off unless needed.
The default fixture root is `conformance` inside the selected corpus's `Evaluations` directory, not the caller's working directory. `--fixtures` overrides that root; `--fixture` selects names, and `--harnesses claude,codex` narrows adapters.
`--output json` is this command's structured format, not proof of a passing run.

For install-only CI without a harness, credentials or model quota:

```bash
cratis ai test --source <corpus> --install-only --output json
```

This runs install-phase checks for declared harness ids (or the configured ids
when a fixture declares none), narrowed by `--harnesses`. Result-phase checks
stay `not_run`; no install checks means skipped, not behavioral conformance.
Normal mode rejects missing/modified installations unless corpus-source mode is
selected. `--source`/`CRATIS_AI_SOURCE` selects a trusted local corpus.

Fixtures require a non-optional result check even in install-only mode. File
checks choose one path/glob; an empty glob match fails. Install checks cannot be
commands. A result command uses `run: ["executable", "argument"]` with no implicit
shell and cannot also declare file path/glob/pattern fields. Invalid check shapes
are errors. Paths and links cannot escape the workspace.

A timeout kills the process tree; output is capped. Requested `--timeout` and
`--max-budget-usd` can lower, not raise, fixture limits. Claude enforces a spending
limit; Codex reports that bound `not_enforced`. Missing harnesses/credentials are
skipped with a reason, never passed. Exit 0 can mean all skipped or no selected
runs: inspect counts and `no fixtures ran successfully`. Exit 1 means fixture,
harness or check failures/errors; exit 2 means usage/install errors. Installed
file hashes, observed tool reads and check results are separate evidence levels;
unknown reads remain unknown. `--keep-transcripts` retains best-effort-redacted
temporary output; inspect it for secrets before sharing. Passing install checks
is not proof that an agent read or obeyed the guidance.
