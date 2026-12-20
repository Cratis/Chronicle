<!-- cratis-ai-managed: skills/cratis-chronicle-cli-operations/references/command-effects.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Chronicle CLI effects

## Contents

- Effect of each command
- Preflight for a write

## Effect of each command

Use the catalog entry from `cratis llm-context --topic "<command>"` when it differs from this table. Effects are `read-only`, `local`, `mutating` and `destructive`; every other or unknown
effect is a state change. `requiresConfirmation=true` fails non-interactively
without `--yes`, independently of effect. Confirmation is not authorization.

All paths below start with `cratis chronicle`. These classifications are examples, not an allowlist.

| Path | Effect | requiresConfirmation |
| --- | --- | --- |
| `login` | local | false |
| `logout` | local | false |
| `workbench` | destructive | false (its actions have their own dialogs) |
| `applications add` | mutating | false |
| `applications remove` | destructive | true |
| `constraints reindex` | destructive | true |
| `jobs delete` | destructive | true |
| `jobs resume` | mutating | true |
| `jobs stop` | mutating | true |
| `observers clear-partition-quarantine` | mutating | true |
| `observers clear-quarantine` | mutating | true |
| `observers fast-forward` | destructive | true |
| `observers remove` | destructive | true |
| `observers replay` | destructive | true |
| `observers replay-partition` | destructive | true |
| `observers retry-failed-partitions` | mutating | true |
| `observers retry-partition` | mutating | true |
| `recommendations ignore` | mutating | true |
| `recommendations perform` | destructive | true |
| `streams closed reopen` | mutating | true |
| `subscriptions add` | mutating | false |
| `subscriptions remove` | destructive | true |
| `users add` | mutating | false |
| `users remove` | destructive | true |

See [recovery outcomes](recovery-and-comparison.md) for refusals and
acceptance versus completed work. `jobs delete` exits nonzero on declined/unavailable
confirmation; success means deletion requested, not completed removal.

The catalog marks `report-error` read-only, but it puts its title and body into an
external browser issue form, so the guard deliberately blocks it. Never use it for
diagnosis or put identifiers, payloads or credentials in it. The server version
comes from the read-only `cratis version` inventory and from `diagnose`. The
`compatible` field of `cratis version` only means the server answered, and the
command exits 0 when it did not; gate a deployment with `check-release`.

- `observers remove` deletes the observer definition, its state, handled counts, failures and projection definition across all namespaces. Materialized read-model rows remain. A reactor or reducer is refused while it is running or a client is still subscribed; a projection is refused while a connected client declares it, and kernel-owned projections are never removable (an abandoned projection with an active kernel subscription can be removed). There is no force flag: stop the declaring application and retry. Ask the operator to confirm removal, not a replay, for that store: a re-registered observer starts over rather than resuming, and by default catches up from the start of the sequence unless it is configured to start at the tail.
- `observers clear-partition-quarantine` resets the retry budget and retries at once unless `--no-retry` is set. With `--no-retry` automatic retries still resume on the normal retry schedule, so the handler runs again without another command.
- `workbench` is a destructive-capable interactive surface and uses table output only.

The guard covers `chronicle` only. Other top-level groups, such as `direct`, are
outside its scope even where their commands declare `mutating`.
Do not infer authorization from the absence of a guard.

## Preflight for a write

1. Identify the exact server, store, namespace, sequence and target. Use a read-only Chronicle command with the same target overrides and `--debug` to [verify the redacted effective target](setup-and-target.md#reach-the-right-server). Capture pre-state and the failure that justifies the operation.
2. Show the intended change and dry run where supported. Prepare an inverse or compensation when possible. Obtain explicit authorization for the exact action and separate authorization for an irreversible action.
3. Re-read the target immediately before acting. Stop on drift. A command with a confirmation prompt needs `--yes` in a non-interactive session; that flag confirms the operation, not authorization. Additive `users add`, `applications add` and `subscriptions add` do not prompt. Without `--yes`, unavailable noninteractive confirmation is a validation error (exit 5), `Confirmation is required for this destructive command in a non-interactive environment`, with a hint to re-run with `--yes`; an interactive decline instead prints `Aborted.` and exits zero, and a command-specific refusal has its own handling. None of these authorizes a mutation. Do not infer execution from exit zero alone.
4. If the installed guard blocks the operation, do not retry or bypass it. `--yes` and operator approval in chat do not override a refusal: the guard's setting is inherited when the harness starts. The person can perform the operation themselves or explicitly configure `CRATIS_HOOKS_ALLOW_STORE_MUTATIONS=1` in the environment used to start the harness; never set it inline or retry around the guard. Report the exact command, target, intended change and why it is needed for an authorized operator to handle.
