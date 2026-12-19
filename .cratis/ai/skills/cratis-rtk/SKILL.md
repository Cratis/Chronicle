---
name: cratis-rtk
description: Use when shell commands run through rtk (Rust Token Killer), rewritten by an agent hook or prefixed by hand, and the task needs condensed versus exact output, output recovered from a recall hint, or an rtk rewrite or refusal understood. Not for choosing or proving CI gates (use `cratis-engineering-ci-gates`), installing or configuring rtk, or wrapping scripts, hooks and CI.
license: MIT
compatibility: Local shell; rtk is optional and must already be installed.
---
<!-- cratis-ai-managed: skills/cratis-rtk/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Token-optimized commands with rtk

## Contents

- How rtk works
- Default path
- Capability catalog
- Boundaries

## How rtk works

RTK is an optional shell-command proxy for skimming output in an agent session. A hook can rewrite a native command to its RTK form, or the agent can opt in explicitly. A filter can group, truncate or drop lines, and buffering can change timing. Argument rewriting, error display, fallback and exit handling are tool-specific. For example, RTK's .NET formatter defaults to check mode, npm can insert `run`, and curl runs silently and can replace a failed response with a diagnostic. Use the native command when exact execution matters. Names in examples are illustrative.

## Default path

1. Use a supported read-only filter for orientation only. Check `command -v rtk`, then `rtk --help` for the needed subcommand. If RTK or the needed capability is absent, use the native command. If RTK reports a hook integrity failure, report it; leave repair to the operator and use the approved native route. Do not install RTK to finish a task.
2. Skim a compact status and recent history, for example `rtk git status && rtk git log -5`. Prefix only the intended external tools, never shell builtins or keywords. A summary gives leads, not proof of absence: verify a missing match, exact path, diagnostic or other decision-critical detail against unfiltered output.
3. If the result includes a recovery hint, use the indicated recall command if supported, or read the indicated log with the file tool. Check that the needed evidence is present and the entry is not truncated before relying on it. No usable recovery: use the native route. Before rerunning anything effectful, confirm whether it already took effect and that a rerun is authorized.

For exact bytes or exit behavior, parsing, or interactive/streaming work, run the native command (for example `git status --porcelain`) where the host will not rewrite it. For file content and edit anchors, prefer direct file tools without post-tool compression. If an active RTK hook rewrites an authorized ordinary command, inspect it with `rtk rewrite '<command>'` or the host's hook check. Only to opt out of compression, use `RTK_DISABLED=1 <cmd>` where supported and confirm it is not rewritten. Choose `rtk bypass` only for an unguarded, noninteractive call when streaming unfiltered output with savings tracking is useful and the installed CLI exposes it (`rtk proxy` is the alias; check help, don't assume). It still pipes the child output. If no approved unfiltered route is available, report the limitation instead of acting on incomplete evidence.

Keep guarded commands, including PR operations and release actions, native, and use direct file tools or native readers for tracked skill reads. Guards and read tracking do not all recognize the same wrapper forms. If the host would rewrite one of these calls, use an approved native route or ask the operator; do not change command shape to get around enforcement. Use `cratis-engineering-ci-gates` for gate selection and evidence.

## Capability catalog

Use these forms to understand or choose filters; capability is not permission to run a command. Unmatched external commands can pass through, but RTK's own command names take precedence.

### Running commands

- `rtk <tool> [args]` — dispatch to the tool-specific wrapper for a skim.
- `rtk bypass <cmd> [args]` (`rtk proxy`) — stream unfiltered output and track the run; use only under the conditions above.
- `RTK_DISABLED=1 <cmd>` — opt that command out of RTK hook rewriting, not the host's policy.
- `rtk run <program> [args]` — run an argument vector without filtering or tracking; prefer direct native execution.
- `rtk run -c '<script>' [--shell <shell>]` — run a quoted script through a shell; name the shell only if the script needs it.
- `rtk err <cmd>` — skim errors and warnings from a tool without a dedicated filter.
- `rtk test <cmd>` — skim failures from a test runner without a dedicated filter.
- `rtk summary <cmd>` — heuristic summary for otherwise unfamiliar output.
- `--shell <shell>` on `err`, `test` and `summary` — interpret one quoted script instead of literal arguments.
- `rtk pipe` — filter already-produced stdin with detection; use `-f <filter>` to select a known filter explicitly (for example `git-diff`), or `--passthrough` to forward stdin unchanged.
- `rtk log [file]` — deduplicate a noisy log; omit the file to read stdin.
- `-v`, `-vv`, `-vvv` before the subcommand — increasing RTK diagnostics; `rtk help` or `rtk --help` inspects the CLI, and `rtk --version` identifies the installed binary.
- `--skip-env` — sets `SKIP_ENV_VALIDATION=1` for `rtk npm` and generic `npx`/`bunx` (`bun x`) fallback routes only. Use only when intentionally authorized to skip the child's validation; specialized routes do not take this flag through.

### Files and search

- `rtk read <file>...` — file content, full by default. `--level minimal` drops comments; `--level aggressive` keeps only imports, signatures, types and constants. `-m <n>` gives a structural preview of at most n lines; `--head-lines <n>` and `--tail-lines <n>` keep the first or last n lines; `-n` adds line numbers.
- `rtk ls`, `rtk tree` — compact listings; native flags pass through.
- `rtk find <find args>` — results as a compact tree; native `find` syntax.
- `rtk grep <pattern> [path] [grep or rg flags]` — matches grouped by file, long lines cut, results capped. `--max-len <n>` and `--max <n>` raise the caps; `--context-only` shows only the match context.
- `rtk rg <args>`, `rtk ast-grep <args>` — the same grouping over ripgrep and ast-grep.
- `rtk diff <a> <b>` — changed lines only; exit 0 identical, 1 different, 2 an operand cannot be read. `rtk diff -` condenses a unified diff from stdin.
- `rtk json <file>` — compact values; `--keys-only` for structure; `-d <n>` sets depth.
- `rtk smart <file>` — short heuristic summary for orientation. `--model` and `--force-download` are accepted but do not select or download a model.
- `rtk wc <args>` — counts without paths and padding.
- `rtk deps [path]` — project dependency summary.
- `rtk env [-f <name>]` — environment variables by category. Values are printed unmasked; never use it to inspect secrets.

### Version control and hosting

- `rtk git status` — compact working tree overview; use native `git status --porcelain` for parsing.
- `rtk git log` — compact history for browsing commits.
- `rtk git diff` — condensed patch or stats for orientation, not edit anchors.
- `rtk git show` — compact commit and patch inspection for orientation.
- `rtk git branch` — compact branch listings; use native Git to make changes.
- `rtk git worktree` — compact worktree listing; use native Git for exact paths or changes.
- `rtk git ls-tree` — compact tree entries, with plain path lists grouped by directory; use native Git for exact paths.
- `rtk git stash` — condensed stash list, show or action result; use native Git for changes.
- `rtk git add|commit|checkout|push|pull|fetch` — compact write or synchronization results; keep those operations native when executing them.
- `rtk git -C <path>` — choose a working directory before the subcommand; repeated `-C` follows Git resolution.
- `rtk git -c <key=value>` — set per-call Git configuration; may be repeated.
- `--git-dir` / `--work-tree` on `rtk git` — locate Git metadata or the working tree explicitly.
- `--no-pager` / `--no-optional-locks` on `rtk git` — disable paging or optional Git locks for a call.
- `--bare` / `--literal-pathspecs` on `rtk git` — use bare-repository semantics or treat pathspecs literally.
- `rtk gh <pr|issue|run|repo|api> …` — browse compact GitHub output; run guarded actions or structured queries natively.
- `rtk glab <mr|issue|ci|pipeline|api> …` — browse compact GitLab output; choose a different repository with `-R <owner/repo>` or group with `-g <group>`.
- `rtk gt log|branch` — compact Graphite stack or branch inspection.
- `rtk gt submit|sync|restack|create` — compact Graphite mutation results; use native execution for those actions.

### Build, test and lint

These wrappers are for inspecting output, not gate evidence. An entry describing a mutation does not recommend running it through RTK.

- `rtk dotnet build` — skim compile diagnostics.
- `rtk dotnet test` — skim test failures and totals.
- `rtk dotnet restore` — skim restore results and diagnostics.
- `rtk dotnet format` — checks by injecting `--verify-no-changes`; for an authorized fix prefer native `dotnet format` on the approved unrewritten route.
- `--write` on `rtk dotnet format` — opt out of check-mode injection; omit any explicit `--verify-no-changes` for a write.
- `--report <path>` on `rtk dotnet format` — keep the formatter's report at a chosen path instead of using RTK's temporary report.
- `rtk npm` — compact npm output; use `npm run <script>` explicitly because RTK inserts `run` for a bare name it does not recognize as a subcommand.
- `rtk npx` — routes TypeScript, ESLint, selected Prisma commands, Next.js, Prettier and Playwright to dedicated handlers; use the generic route for other package runners.
- `rtk pnpm list` — compact dependency tree; set `--depth <n>` to include transitive levels.
- `rtk pnpm outdated` — skim package versions and updates.
- `rtk pnpm install` — compact install results without progress noise.
- `rtk pnpm typecheck` — group compiler diagnostics through the TypeScript filter.
- `-F <filter>` on `rtk pnpm` — select workspace packages; repeat for multiple selectors.
- `-r` on `rtk pnpm` — operate across workspace packages.
- `-w` on `rtk pnpm` — operate at the workspace root.
- `rtk bun install|add|remove` — skim dependency updates.
- `rtk bun run|build|test` — skim script output, build errors or test failures.
- `rtk bun pm ls` — skim the installed package list.
- `rtk bunx` / `rtk bun x` — run a package binary, with specialized TypeScript and ESLint routes and a generic output filter otherwise.
- `rtk deno run|task` — skim script or task output.
- `rtk deno check|lint|test|compile` — skim diagnostics, failures or compile results.
- `rtk deno install` — skim dependency installation output.
- `rtk tsc` — group compiler diagnostics by file.
- `rtk lint` — group ESLint violations by rule.
- `rtk prettier` — skim formatter results; use native for exact invocation.
- `rtk format [prettier|black|ruff|biome] [args]` — skim formatter results; omit the name for project detection. May write files: Black gets `--check` unless `--check` or `--diff` is present, but Ruff gets `format`, not a check. Prefer a named native formatter for an intentional check or write.
- `rtk jest` — skim Jest failures.
- `rtk vitest` — skim Vitest failures.
- `rtk playwright` — skim end-to-end test results and failures.
- `rtk next` — skim Next.js build results.
- `rtk ng` — skim Angular build tables; other Angular commands pass through.
- `rtk prisma generate` — skim Prisma client generation.
- `rtk prisma migrate dev` — compact development migration output; `--name <name>` names the migration.
- `rtk prisma migrate status` — skim applied and pending migrations.
- `rtk prisma migrate deploy` — compact deployment results; deploy natively under the applicable approval.
- `rtk prisma db-push` — compact schema push results; perform the write natively under the applicable approval.
- `rtk cargo` — skim Rust build/check, test and Clippy diagnostics.
- `rtk ctest` — skim CTest results.
- `rtk pytest` — skim Python test failures.
- `rtk ruff` — skim lint or format results.
- `rtk mypy` — skim grouped type errors.
- `rtk pip` — skim package management output; the wrapper can detect uv.
- `rtk uv` — skim `uv run` output while keeping uv's managed environment.
- `rtk go test` — skim failures from Go's test stream.
- `rtk go build` — skim Go build errors.
- `rtk go vet` — skim static-analysis diagnostics.
- `rtk golangci-lint run` — skim grouped Go lint findings; other invocations pass through.
- `rtk gradlew` — skim Gradle wrapper build, test and lint output.
- `rtk mvn` / `rtk mvnd` — skim build goals and test results from Maven or its daemon.
- `rtk sbt test|compile|run` — skim Scala test failures, compiler diagnostics or app output.
- `rtk rake` — skim Ruby tasks and Minitest output.
- `rtk rspec` — skim Ruby spec failures.
- `rtk rubocop` — skim Ruby lint offenses.
- `rtk php` — skim supported Artisan and syntax-check output.
- `rtk phpunit` — skim PHP unit test failures.
- `rtk pest` — skim Pest test results.
- `rtk paratest` — skim parallel PHP test results.
- `rtk phpt` — skim PHP's `run-tests.php` cases and failure diffs.
- `rtk phpstan` — skim PHP static-analysis results.
- `rtk ecs` — skim EasyCodingStandard results.
- `rtk pint` — skim Laravel Pint results.
- `rtk sqlfluff` — skim SQL lint or fix results.

### Data and infrastructure

- `rtk psql` — compact query output, not machine-readable result bytes.
- `rtk docker ps` — list containers compactly; `-a` includes stopped ones.
- `rtk docker images` — browse images by name, tag and size.
- `rtk docker logs <container>` — skim deduplicated container logs.
- `rtk docker compose ps` — browse service status and ports; `-a` includes stopped services.
- `rtk docker compose logs [service]` — deduplicated Compose logs; use `--tail <n>` to change how many recent lines to fetch.
- `rtk docker compose build [service]` — skim build output across services or for one named service.
- `rtk kubectl get` / `rtk oc get` — browse resources; pods and services have compact tables.
- `rtk kubectl pods|services` / `rtk oc pods|services` — shortcuts for those listings; `-n <namespace>` scopes them and `-A` spans namespaces. Use native `get` for exact output or custom selectors.
- `rtk kubectl logs <pod>` / `rtk oc logs <pod>` — skim logs; `-c <container>` selects one container.
- `rtk aws` — compact selected AWS calls; the wrapper may request JSON itself. Use native AWS output for parsing.
- `rtk nix search` — skim package search results; native JSON or verbose search stays unfiltered.
- `rtk curl` — skim a response body; RTK adds silent mode and on failure may print only a diagnostic, not the whole response.
- `rtk wget <url>` — compact download progress; `-O <file>` selects the destination and `-O -` requests stdout.
- Declarative filters — when looking for a tool without a dedicated command, see [Built-in declarative filters](references/rtk-filters.md) for supported matches, including Biome and Bundler.

### Recovering output

Hints are opportunistic. Ordinary SQLite failure capture skips successes and short failures; some filters explicitly store elided output. A file-path hint points to a stored log; read it directly. With recovery off there is no hint.

- `rtk recall <hash>` — retrieve the stored portion behind a hint; a unique hash prefix is enough.
- `--full` — print the full **stored entry**, not necessarily original stdout/stderr; the stored entry can omit data because of capture and size caps.
- `--from <n>` — start from one-based line `n` of the entry.
- `--lines <n>` — read the first `n` lines of the entry; alternative to `--from`.
- `--grep <regex>` — narrow the selected stored lines; an empty match can succeed with exit 0. A missing entry or inaccessible store exits 1, so check stderr and content as well as the status.
- `rtk recall --list` — find recent retained entries when the hash is unknown.
- `RTK_RECALL=0 <cmd>` — turn off recovery capture for one invocation; do not expect a hint.

### Hook and rewrite inspection

- `rtk rewrite <cmd>` — prints the command the hook would run. Exit 0: rewritten and covered by allow rules; 1: no rewrite, the command runs unchanged; 2: a deny rule matched; 3: rewritten, approval left to the agent host. A command already in rtk form comes back as itself under 0 or 3.
- `rtk hook check [--agent <name>] <cmd>` — dry run of the hook's rewrite for one agent.
- A refused call whose message names an `rtk` command comes from a pipeline route the user configured (for example a whole-file read of a large file). Run the suggested command when it answers the need; when exact content is needed, read just the needed range or say why instead of working around the refusal. A whole-file `rtk read`, including a rewritten `cat`, can print such a message instead of the file and exit 1.
- `rtk init --show` — inspect hook and instruction installation and integrity.
- `rtk verify` — check hook integrity and run declarative filter inline tests; use `--filter <name>` for one filter or `--require-all` to fail if any filter lacks tests.
- Hook processors are host integrations, not manual command wrappers. See [Hook diagnostics and RTK administration](references/rtk-administration.md) for rewrite rules, processors, setup, trust and configuration, or for savings and usage reports.

### Pipeline and proxy capabilities

- `rtk pipeline` — inspect, diagnose or administer the host's rules for rewriting, compression and refusal; see [Pipeline inspection and management](references/rtk-administration.md) when commands or tool results are unexpectedly rewritten.
- `rtk methods`, `rtk plugins`, `rtk tasks` — inspect or extend pipeline methods and task bindings; see the administration reference for conditions and options.
- `rtk llm-proxy` / `rtk claude` — optional separate model-request proxy, not the shell wrapper; see [Model proxy and retrieval](references/rtk-administration.md) for daemon controls and `rtk_retrieve`.

## Boundaries

- Keep scripts, hooks and CI native: rtk changes output shape and is not installed everywhere, and those consumers parse output and rely on exit codes.
- Never put `grep`, `sort`, `head` or `tail` after a gate to prove its result: the pipe can obscure the gate's status and discard diagnostics. Use the approved gate and its exit code.
- RTK is a standalone shell tool, not an application SDK; no language reference is needed.
