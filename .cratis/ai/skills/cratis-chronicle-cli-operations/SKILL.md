---
name: cratis-chronicle-cli-operations
description: Use when inspecting a live Chronicle store, gating a release or deploy, running an authorized store operation, installing/updating AI guidance (`cratis ai`), updating the CLI and its templates (`cratis update`) or running `cratis new` unattended in CI via the cratis CLI; lists every `cratis chronicle` command. Not for picking MCP tools (use cratis-chronicle-mcp-inspection) or kernel configuration (use cratis-chronicle-deploy-kernel).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-chronicle-cli-operations/SKILL.md -->

# Inspect a running Chronicle store with `cratis`

## Contents

- When to use it
- How it behaves
- Default path: read-only inspection of one target
- Command catalog
- Choose the next path

`cratis chronicle` is the Chronicle command group of the Cratis command-line tool. Most commands connect to a running Chronicle server and read or operate on one event store and namespace (a few span the server). The exceptions: `logout` and `auth status` read only local configuration, and `report-error` only opens a browser. Placeholders such as `<store>` and `<observer-id>` are illustrative.

## When to use it

- Use it for terminal or scripted inspection, deployment gates (`diagnose`, `check-release`) and authorized operator recovery.
- Prefer the Chronicle MCP tools (`cratis-chronicle-mcp-inspection` skill) when the agent already has them and only needs to look.
- Watch a store live in the terminal dashboard (`cratis-cli-terminal-workbench` skill); correct individual events in the browser Workbench (`cratis-chronicle-web-workbench` skill).
- Append events from the application's SDK. Configure the kernel itself with the `cratis-chronicle-deploy-kernel` skill.

## How it behaves

- **Target.** The server is `--server`, then `CHRONICLE_CONNECTION_STRING`, then the active context, then `chronicle://localhost:35000`. The store and namespace are `-e`/`-n`, then the active context, then `default` and `Default`. `--debug` prints the resolved, redacted target on stderr. In an interactive terminal without `-e` or `--yes`, a store-scoped command whose context has no store, or names one the server no longer has, prompts for a store and saves the choice as the context default before it runs, even for a read. Pass `-e` and `-n` explicitly.
- **Output.** `-o auto` gives, in order: `json-compact` to a detected AI agent, `plain` when `NO_COLOR` is nonempty, `json` when stdout is redirected, and `table` otherwise. `-q` overrides any `-o` value except `json` and `json-compact`, which it turns into a JSON list of identifiers. In scripts and CI pass `-o` explicitly and pin the CLI version the parser was written against; output formats can change between CLI versions.
- **Confirmation.** A command with `requiresConfirmation` prompts in a terminal and fails with exit 5 in a non-interactive session unless `--yes` is given. `--yes` confirms; it never authorizes.
- **Exit codes.** 0 success, 1 not found, 2 unreachable, 3 server error or unhealthy, 4 authentication, 5 invalid input, refusal or missing confirmation, 8 outcome unverified (`constraints reindex --wait`), 10 internal failure. Branch on the code, not the text.
- **Accepted is not done.** Recovery commands often return once the server accepts the request and finish in the background. Re-read the state to learn the outcome.

## Default path: read-only inspection of one target

Start with an installed CLI, a trusted server endpoint, read access and the exact event store and namespace.

1. Establish the intended server, store and namespace. If the target or credentials are unclear, read [setup and target](references/setup-and-target.md#reach-the-right-server). Do not run `cratis context list` or `context show` while a saved context might contain embedded credentials: they print saved servers verbatim. `chronicle auth status` redacts the saved server to scheme, hosts, ports and TLS state, and the login binding to host and port (or, for a binding saved as a URL, the same as the server); it can still show the saved username and client ID, never the token or client secret. None of them shows the effective target.
2. Pick the command from the catalog below. Run `cratis llm-context --index` to find the group, then `cratis llm-context --topic "<group or command>"` to confirm the command, flags, `effect` and `requiresConfirmation` before relying on them; use `--full` only when you need the whole catalog. If the CLI rejects these options, run `cratis update`. Use only `read-only` commands for diagnosis, never `report-error`; treat unknown effects as changes. Use `cratis llm-context --schema` for the catalog schema or `cratis <group> --help` for one group.
3. Read the smallest relevant scope and verify the effective target from the redacted `--debug` output on stderr. For example, inspect one observer:

   ```bash
   cratis chronicle observers show <observer-id> -e <store> -n <namespace> --debug -o json-compact
   ```

   Stop if the resolved server, store or namespace differs from the intended target. Confirm the returned observer and sequence before checking its position. If absent, recheck scope and registration. Use [inspection results](references/inspection.md) to distinguish failed partitions, quarantine and lag. Redact sensitive identifiers and payloads before sharing results.

## Command catalog

Every command starts with `cratis chronicle`. Effect is the strongest change the command can make: **read** observes only, **local** changes this machine only, **mutating** changes store state without removing any, **destructive** removes or resets store state, **external** sends text off this machine.

| Command | Effect | Use it to |
| --- | --- | --- |
| `diagnose` | read | Check the health of one namespace, a store (`--all-namespaces`) or the whole server (`--all-event-stores`). `--require-observer <id>` gates on named observers; `--watch --interval <seconds>` refreshes |
| `check-release --release <file>` | read | Check that a release (minimum kernel, wire contracts, event type schemas) is compatible with the server before deploying it. Takes `-e`, not `-n` |
| `event-stores list` | read | Find valid `-e` values |
| `namespaces list` | read | Find valid `-n` values in a store |
| `event-types list`, `event-types show <type>` | read | See the registered event types and one type's JSON schema |
| `events get` | read | Read events from a sequence, filtered by `--from`, `--to`, `--event-source-id`, `--event-type` and `--sequence`. `--event-type` matches identifiers only (a `+gen` suffix is ignored); check `generation` in JSON output |
| `events tail` | read | Read the highest used sequence number, optionally for `--event-type` (identifiers only; a `+gen` suffix is ignored), `--event-source-id` or `--sequence`. It is not an event count |
| `streams closed list` | read | List closed stream scopes. `--event-source-id`, `--event-source-type`, `--event-stream-type`, `--event-stream-id` and `--sequence` narrow the scope |
| `streams closed reopen --reason <text>` | mutating | Repair one exact mistaken manual closure, named by the same scope options |
| `observers list` | read | List observers with state and position. `-t/--type reactor`, `reducer` or `projection` filters by kind; `all` is the default |
| `observers show <observer>` | read | Read one observer's state, position and subscription |
| `observers retry-partition <observer> <partition>` | mutating | Retry one failed partition once the cause is fixed |
| `observers retry-failed-partitions <observer>` | mutating | Retry every failed partition of one observer |
| `observers clear-quarantine <observer>` | mutating | Lift an observer quarantine |
| `observers clear-partition-quarantine <observer> <partition>` | mutating | Lift a partition quarantine and retry it now (`--no-retry` skips the immediate retry; automatic retries resume on the normal retry schedule) |
| `observers replay <observer>` | destructive | Rebuild everything the observer produced, from the first event. A subscription observer (`<subscription-id>-><consumer-store>`, sequence `outbox`) forwards its outbox again and may duplicate events in the consumer store: it needs explicit producer `-e` and `-n` and approval for duplicates (see [recovery outcomes](references/recovery-and-comparison.md)) |
| `observers replay-partition <observer> <partition>` | destructive | Rebuild one partition from its first event; a reactor's side effects for that partition repeat, except in `[OnceOnly]` handlers, which replay skips |
| `observers fast-forward <observer>` | destructive | Skip the unhandled backlog and discard failed partitions |
| `observers remove <observer>` | destructive | Delete an abandoned observer and everything kept for it |
| `failed-partitions list`, `failed-partitions show <observer> <partition>` | read | List failed partitions (`--observer <id>` narrows) and read one with its attempts (`--detailed` adds full stack traces and every attempt) |
| `projections list`, `projections show <id>` | read | See the registered projection definitions and one declaration |
| `read-models list` | read | List read model definitions and their identifiers |
| `read-models get <read-model> <key>` | read | Read one instance |
| `read-models instances <read-model>` | read | Page through instances (`--page`, `--page-size`) |
| `read-models snapshots <read-model> <key>` | read | Read how one instance changed event by event |
| `read-models occurrences <read-model-type>` | read | List the replay history with container and revert container names (`--generation` narrows) |
| `recommendations list` | read | See what the kernel recommends, such as a replay after a definition change |
| `recommendations perform <id>` | destructive | Carry out a recommendation |
| `recommendations ignore <id>` | mutating | Dismiss a recommendation |
| `jobs list`, `jobs get <job>` | read | See replays and other background jobs, and one job's progress |
| `jobs stop <job>`, `jobs resume <job>` | mutating | Pause or continue a job |
| `jobs delete <job>` | destructive | Remove a job and its retained state |
| `constraints reindex [name...]` | destructive | Rebuild the named unique and closing constraint indexes, or every applicable one when none is named, from a sequence (`--event-sequence`, `--wait`) |
| `subscriptions list` | read | List event store subscriptions: event types flowing into this store from another store |
| `subscriptions add <id> <source-store> <event-types>` | mutating | Subscribe this store to event types of another store |
| `subscriptions remove <id>` | destructive | Remove a subscription |
| `identities list` | read | Map the identity recorded on events to a name and user name |
| `users list`, `users add <name> <email> <password>`, `users remove <user-id>` | read, mutating, destructive | Manage the users who sign in to the Workbench and the CLI |
| `applications list`, `applications add <client-id> <client-secret>`, `applications remove <app-id>` | read, mutating, destructive | Manage the client-credential applications that SDK clients connect as |
| `login <user>`, `logout` | local | Cache or clear a user session for the target server. `--secret <password>` signs in without a prompt |
| `auth status` | read | Show the active context's saved login and client credentials: username, client ID and whether a secret is set, never the token or secret. JSON includes both identifiers; the readable view shows the username when a login is saved, otherwise the client ID. `loginMatchesServer` says whether the saved login's token is usable for the selected connection. Reads local configuration only. Redacts the saved server to scheme, host, port and TLS state, and the login binding to host and port (a binding saved as a URL keeps its scheme and TLS state) |
| `workbench` | destructive, interactive | Open the terminal dashboard (`--interval <seconds>` sets the refresh). See the `cratis-cli-terminal-workbench` skill |
| `report-error` | external | Open a prefilled public issue form in the browser (`--title`, `--body`; it prompts for both unless `-q`). The catalog calls it read-only, but the text leaves this machine: never use it for diagnosis, and keep identifiers, payloads and credentials out of it |

Options on every command: `-o/--output` (`auto`, `table`, `plain`, `json`, `json-compact`), `-q/--quiet`, `-y/--yes`, `--debug` and `--environment <name>` (selects the project environment; it does not choose the Chronicle server). Every `cratis chronicle` command except `logout` and `report-error`, and `cratis version`, adds `--server <connection-string>`; `auth status` only compares the saved login with it. Store-scoped commands add `-e/--event-store` and `-n/--namespace`; `check-release` takes only `-e`, and `event-stores list`, `login`, `auth status` and `version` take neither. Every `observers` command that names an observer, and `read-models get` and `snapshots`, add `--sequence <id>` for an event sequence other than the event log; the observer write commands look up the observer's own sequence when it is omitted.

These commands outside `cratis chronicle` set the target, set up the tool and compare a model:

| Command | Effect | Use it to |
| --- | --- | --- |
| `cratis context list`, `context show`, `context path` | read | See the saved contexts, the active one and where the configuration file is. `list` and `show` print saved servers verbatim |
| `cratis context create <name>` | local | Save a target (`--server`, `-e`, `-n`) |
| `cratis context set <name>` | local | Switch the active context |
| `cratis context set-value <key> <value>` | local | Change one value of the active context |
| `cratis context rename <old> <new>`, `context delete <name>` | local | Rename or remove a saved context |
| `cratis version` | read | Inventory: the CLI, Screenplay and server versions, the server commit and newer releases. Its `compatible` field only means the server answered, and it exits 0 when the server is unreachable; gate a deployment with `check-release` |
| `cratis get-started` | read | Show the active context, its authentication state, whether connection setup succeeded, and starter commands; `-o json` reports that as `canConnect`. A guide, not a health check: `canConnect: true` does not prove the server answered, and it exits 0 when setup fails (4 only when the CLI would reuse a matching saved login whose token is unusable: missing, without a readable expiry, expired, or expiring within a minute), and with no CLI configuration it exits 0 with setup instructions (`-o json` returns only `configured: false`) |
| `cratis llm-context` | read | Print the full command catalog with each command's flags, `effect` and `requiresConfirmation`; `--index` lists groups and root commands, `--topic "<group or command>"` prints one part, `--full` names the full catalog, `--schema` prints its JSON Schema |
| `cratis init` | local | Write `CHRONICLE.md` and configure the project's AI tools. `--tool claude`, `copilot`, `cursor`, `windsurf` or `pi` targets one tool instead of detecting them; `--force` overwrites existing files; `--no-commands` skips slash commands and prompt files; `--no-context` leaves the tool's instruction file alone; `--refresh` only re-captures the catalog snapshot |
| `cratis completions bash`, `zsh`, `fish`, `powershell` | read | Print that shell's completion script to stdout |
| `cratis completions install` | local | Add completions to the shell configuration (`--shell bash`, `zsh` or `fish` when `$SHELL` is not the target; `--force` re-adds the line) |
| `cratis screenplay conform-namespace <model-root>` | read | Compare an authored `.play` model with what one store, namespace and sequence observed (`-e`, `-n`, `--sequence`, `--from`, `--to`, `--max-events`, `--fail-on-drift`) |

**Not in the CLI:** appending events, and redacting, revising or compensating individual events. Applications append through their SDK. The event corrections are browser Workbench operations (`cratis-chronicle-web-workbench` skill) and need separate authorization. Removing annotation keywords stored in event type schemas is a kernel EventTypes service operation (`cratis-chronicle-evolve-event`).

## Choose the next path

- **Setup, target or authentication:** [Setup and target](references/setup-and-target.md) covers installation, connection precedence, contexts and login. Verify the resolved target before returning to inspection.
- **Reading results:** [Inspection results](references/inspection.md) covers output formats, every exit code, which command answers which question, and the `diagnose` readiness gate.
- **Release gate or model comparison:** [Recovery outcomes and comparison](references/recovery-and-comparison.md) covers `check-release` before a deploy and the read-only Screenplay namespace comparison after one.
- **Authorized recovery:** Check [command effects and write preflight](references/command-effects.md#preflight-for-a-write), then [recovery outcomes](references/recovery-and-comparison.md) for the exact operation. A diagnosis request does not authorize changes. Re-read after an accepted request and verify the actual outcome.
- **CLI upgrades, templates and managed AI installation:** [Project tooling](references/project-tooling.md) covers what `cratis update` changes and leaves alone, running `cratis new` unattended (template version, JSON result, step outcomes), `cratis ai install`/`update` in unattended setups and pinning a reviewed corpus revision.

Leave mutating interactive keys in the terminal Workbench to an operator.
