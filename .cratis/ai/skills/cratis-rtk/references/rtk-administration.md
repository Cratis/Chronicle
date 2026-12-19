<!-- cratis-ai-managed: skills/cratis-rtk/references/rtk-administration.md -->
# RTK administration

## Contents

- Hook diagnostics and setup
- Configuration and trust
- Savings and usage reports
- Pipeline inspection and management
- Model proxy and retrieval

## Hook diagnostics and setup

`rtk rewrite` is a diagnostic and hook protocol; it does not execute the input. Exit 0 means a rewrite covered by allow rules; 1 means no rewrite; 2 means deny (honor it or defer to the host's deny when no message is printed); 3 means a rewrite needing the host's approval decision. A printed command can be identical to the input. Use `rtk hook check --agent <name> '<command>'` to preview the rewrite for a particular host. Agent permission remains with the host.

- Simple shell chains can be rewritten per segment. Do not assume a complex shell construct will be rewritten, or that a rewrite preserves output format.
- A display-only pipe such as `git log | head` can receive filtered producer output; don't use it for native line counts. A trailing `grep` or `rg` can itself be rewritten.
- Plain `head` and `tail` of a file can become ranged `rtk read`; use a file tool for exact content or tracked skill reads.
- File redirects, command substitutions and `sudo`-prefixed invocations are normally left native. For any particular command, inspect the rewrite, not this rule of thumb.
- A pipeline refusal may tell you to use a narrower read. Follow the suggested scope when it answers the question; if it doesn't, stop and get approval rather than hiding the call from the policy.
- `rtk hook claude|trae|codex|cursor|gemini|copilot|droid|antigravity|vibe` — the host runs its processor with a hook payload on stdin.
- `rtk hook opencode [--agent <name>] <cmd>` — the plugin checks a command under the active agent's permissions.

Install or uninstall only at the user's direction. Inspect planned changes before applying them.

- `rtk init` — install instructions and hooks for a supported agent.
- `--agent <name>` — select the host; supported names are `claude`, `cursor`, `trae`, `windsurf`, `cline`, `kilocode`, `antigravity`, `kimi`, `pi`, `hermes`, `droid`, `vibe`, `omp`.
- `--global` — install in the user configuration rather than the project.
- `--codex` — target Codex.
- `--copilot` — target Copilot in VS Code and CLI.
- `--gemini` — target Gemini CLI.
- `--opencode` — also install the OpenCode plugin.
- `--hook-only` — install the hook without the instruction file.
- `--claude-md` — embed the full instructions in `CLAUDE.md` instead of using the normal setup.
- `--auto-patch` — take supported patch steps without prompting; only after review and approval.
- `--no-patch` — leave optional or protected content alone without prompting.
- `--trust-filters` — trust detected filters during setup; review them and get approval first.
- `--no-trust-filters` — leave detected filters disabled.
- `--dry-run` — preview without writing; add `-v` before `init` to see proposed content.
- `--uninstall` — remove RTK setup for the selected host and scope.

## Configuration and trust

- `rtk config` — show the active settings; `rtk config --create` writes a default config file at the reported location.
- `rtk config recall` — inspect recovery mode; `sqlite` stores recoverable output in a database, `tee` writes local logs, and `disabled` turns off recovery. Set a mode only when asked.
- `[hooks] exclude_commands` — exclude command prefixes or `^`-anchored regex matches from rewriting.
- `[hooks] transparent_prefixes` — classify the command inside configured wrapper prefixes such as `direnv exec .`, preserving the wrapper.
- `[hooks] wrap_fish_scripts` — let the Claude hook wrap fish-only scripts with `rtk run --shell fish`.
- `[hooks] suppress_hook_warning` / `RTK_SUPPRESS_HOOK_WARNING` — configure or override the missing-hook warning.
- `[awareness] level` — choose `default`, `high` or `full` instruction detail when initializing.
- `RTK_RECALL_DB` / `RTK_TEE_DIR` / `RTK_DB_PATH` — relocate the recall database, tee logs or savings database respectively.
- `rtk trust --list` — inspect trusted filter files without trusting anything.
- `rtk trust` — approve local filters and the project pipeline after review; `--yes` is the noninteractive form, not a substitute for review. A change to trusted content requires renewal.
- `rtk untrust` — revoke trust for the current project when requested.

Filters and pipeline routes change the evidence an agent sees; never trust them on your own initiative. Treat retained output, command logs, session history and configuration as potentially sensitive. Don't turn them on, share them or mine other projects' sessions without approval.

## Savings and usage reports

- `rtk gain` — inspect estimated savings, never check results.
- `--project` — restrict `gain` to the working project.
- `--history` — show recent wrapped commands.
- `--graph` — graph daily savings.
- `--daily` / `--weekly` / `--monthly` / `--all` — select reporting periods.
- `--format json|csv` — export structured metrics.
- `--failures` — inspect commands that fell back to raw execution because parsing failed.
- `--recalls` — compare elisions and recovery use.
- `--by-method` / `--by-rule` / `--by-layer` / `--by-pipeline` — attribute savings by mechanism, rule, token layer or pipeline.
- `--pipeline <name>` — inspect one pipeline's attribution.
- `--shadow` — inspect savings measured but not applied by shadow rules.
- `--quota` — estimate subscription savings; choose a subscription with `--tier pro|5x|20x`.
- `--watch` — live dashboard; `--text` forces static output even with the model proxy running.
- `--reset` — clear local savings and recall statistics; `--yes` skips the prompt. Only reset on request.
- `rtk discover` — find missed compression in permitted Claude Code session history.
- `--limit <n>` on `discover` — cap reported commands per section.
- `rtk learn` — suggest corrections from permitted Claude Code error history.
- `--min-confidence <0..1>` on `learn` — set minimum confidence for a suggestion.
- `--min-occurrences <n>` on `learn` — omit corrections seen fewer times.
- `--write-rules` on `learn` — generate a project instruction file; review the proposed corrections and get approval before writing.
- `--project <substring>` / `--all` on `discover` and `learn` — narrow by project path or scan all projects with approval.
- `--since <days>` on `discover` and `learn` — limit history by age.
- `--format json` on `discover` and `learn` — produce structured output.
- `rtk session` — inspect adoption across Claude Code sessions.
- `rtk cc-economics` — compare Claude Code spending with savings; use `--daily`, `--weekly`, `--monthly` or `--all` for trends and `--format json|csv` for exports.
- `rtk hook-audit` — inspect rewrite metrics when the operator enabled `RTK_HOOK_AUDIT=1`; `--since <days>` limits the period, `0` includes all history.
- `rtk telemetry status` — inspect consent and availability.
- `rtk telemetry enable` / `disable` — opt in or out at the user's direction; `RTK_TELEMETRY_DISABLED=1` blocks telemetry.
- `rtk telemetry forget` — remove local telemetry identity on request.

## Pipeline inspection and management

Pipelines can add conditions, routes (including refusals), compression methods and delegated tasks. Post-tool rules can reshape a built-in file or search tool's result too. These features require the engine-enabled distribution; check `rtk --help` rather than assuming the CLI supports them. Use read-only inspection by default and change settings or share content only at the user's direction.

- `rtk pipeline show [name]` — print the resolved pipeline, or a named built-in literal such as `rtk:posthook`.
- `rtk pipeline validate` — check pipeline files and use its exit status for validation.
- `rtk pipeline test` — parse, resolve and validate loaded pipelines.
- `rtk pipeline bench <file>` — compare token counts before and after applying the chain to a local file.
- `rtk pipeline status` — read the latest recorded load problem.
- `rtk pipeline explain` — see the rules that would fire and why.
- `--tool <tool>` on `explain` — select the tool being evaluated, such as `Read`.
- `--file <path>` on `explain` — supply file conditions for a file read.
- `--ranged` on `explain` — with `--file`, simulate a bounded rather than whole-file read.
- `--agent <name>` on `explain` — simulate the active agent (for example `claude-code` or `cursor`).
- `--format <format>` on `explain` — simulate `term`, `json`, `web`, `matches` or `lockfile` content.
- `--command <cmd>` on `explain` — test command conditions for a shell call.
- `--last` on `explain` — inspect the most recent logged decision rather than simulating a call.
- `rtk pipeline log on|off` — enable or disable decision logging (commands and decisions, not tool output content).
- `rtk pipeline log tail` — inspect recent decisions; `--limit <n>` controls how many.
- `rtk pipeline log show` — inspect decisions; `--rule <name>` narrows them and `--limit <n>` caps the count.
- `rtk pipeline search [query]` — find shared candidates; search results are not trusted configuration.
- `rtk pipeline add <source>` — validate and install a reviewed candidate from a local path, `github:<owner>/<repo>`, URL or stdin (`-`).
- `--name <name>` on `add` — install under a chosen name.
- `--shadow` on `add` — collect measurements without applying the pipeline.
- `--force` on `add` — replace a same-name install only with explicit approval.
- `rtk pipeline eval <name>` — examine shadow measurements; `--start` begins and `--stop` ends collection when requested.
- `rtk pipeline promote <name>` — activate a shadow install when authorized; `--discard` deletes it instead and `--force` skips the confirmation, not approval.
- `rtk pipeline share [name]` — preview a share card; `--md` emits Markdown.
- `rtk pipeline share publish` / `rtk pipeline share --gist` — public publishing, not preview; requires separate approval and a clean preflight scan. Do not override that scan.
- `rtk methods list` — inspect registered compression methods and their contracts.
- `rtk plugins new <name>` — scaffold a custom Rust method when authoring an approved plugin.
- `rtk plugins list` — inspect scaffolded and linked methods.
- `rtk plugins build` — build and install an RTK binary with custom methods; an operator setup action.
- `rtk tasks list` — inspect configured delegation bindings; `rtk <task> [args]` invokes a registered task, subject to the same access limits as direct work.

## Model proxy and retrieval

The model proxy runs separately from the shell CLI and can reshape requests between the agent and provider. It needs the separately installed `rtk-proxy` binary. Do not change model routing or send traffic through a proxy without approval.

- `rtk llm-proxy setup` — check daemon availability and discover supported local agents.
- `rtk llm-proxy start` — launch the daemon if not running; `--env` prints environment exports for client setup.
- `rtk llm-proxy stop` — stop the selected daemon.
- `rtk llm-proxy status` — check reachability.
- `rtk llm-proxy stats` — read daemon usage metrics.
- `--bind <address>` on `start`, `stop`, `status` and `stats` — select the daemon address instead of the normal loopback endpoint.
- `rtk llm-proxy config` — inspect or change daemon runtime settings.
- `rtk llm-proxy service` — manage the per-user background service.
- `rtk claude [args]` — launch Claude Code with the proxy when available; it can fall back to direct routing with a warning.
- `rtk_retrieve` — proxy-injected model tool for a marker left by opt-in large-tool-result compression. Use the marker's ID via the model tool, not `rtk recall` or a shell command. The daemon serves retained text from its own store; if it's unavailable, recover from the original source by an authorized read. The proxy retains compressed originals on disk for retrieval, so enable this feature only for suitable content.
