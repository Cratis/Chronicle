<!-- cratis-ai-managed: skills/cratis-chronicle-cli-operations/references/inspection.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Interpret CLI inspection results

## Contents

- Choose the output format
- Where to look
- Gate a deployment on named observers
- Read what comes back

## Choose the output format

There is one output flag, `-o` / `--output`, with values `table`, `plain`,
`json`, `json-compact`, and `auto`. **There is no `--json` flag.**

- `auto` (the default) resolves, in order, to `json-compact` when an AI-agent
  environment is detected, `plain` when `NO_COLOR` is nonempty, `json` when
  stdout is redirected, and `table` otherwise. `-q` overrides the format: it
  prints identifiers, as a JSON list with `-o json` or `-o json-compact`.
- Never rely on `auto` in a script: the same command changes format with the
  environment. Pass `-o` explicitly and pin the CLI version (for example
  `dotnet tool install -g Cratis.Cli --version <version>`); output formats are
  not a stable contract across CLI versions.
- For list output (without `-q`), `plain` prints tab-separated rows with the
  column headers on the first row. Some commands print their own plain layout
  instead; `diagnose -o plain` prints `key=value` lines such as `healthy=True`.
- `-q` / `--quiet` prints identifiers only, one per line — what you want when
  piping one command into another. Combined with a JSON format it yields a JSON
  array of identifiers.
- Prefer `plain` for large listings; JSON repeats every field name on every row.
  Prefer `json`/`json-compact` for `show`/`get` commands where you need the
  nested structure.

Exit codes are stable and worth branching on. JSON errors carry the matching
`error` code.

| Exit | `error` code | Meaning |
| --- | --- | --- |
| 0 | `success` | The command completed |
| 1 | `not_found` | The named resource does not exist in the resolved scope |
| 2 | `connection_error` | The server could not be reached |
| 3 | `server_error` | The server reported an error; also an unhealthy or incomplete `diagnose` and an unknown `check-release` |
| 4 | `authentication_error` | Credentials missing, refused or expired |
| 5 | `validation_error` | Invalid input or state; also a missing confirmation and an incompatible `check-release` |
| 6 | `changes_pending` | A read-only render check found pending artifact changes |
| 7 | `drift_detected` | A check asked to fail on drift found drift between a model and what it observed |
| 8 | `inconclusive` | A check asked to fail on drift could neither establish nor rule it out, for example after a partial scan |
| 9 | `strict_unaccepted` | Strict render acceptance failed |
| 10 | `unexpected_error` | Internal CLI failure |

Chronicle store commands return 0 to 5, or 10 for an internal CLI failure;
`constraints reindex --wait` exits 8 when it cannot verify the started job's outcome. Otherwise codes 6 and 9 come from rendering and
7 and 8 from model comparison (`cratis screenplay conform-namespace`); none of
them is a Chronicle read failure.

## Where to look

| Question | Where to look |
| --- | --- |
| Is the server healthy at all? | `cratis chronicle diagnose`; `--all-namespaces`, `--all-event-stores`, `--watch --interval <seconds>`; non-zero for unhealthy, quarantined or incomplete checks |
| Which stores and namespaces exist? | `chronicle event-stores list`, then `chronicle namespaces list -e <store>` |
| Which observers exist and where are they? | `chronicle observers list` (`-t reactor`, `reducer` or `projection` to narrow), then `chronicle observers show <id>` |
| Why has this read model stopped updating? | `chronicle failed-partitions list --observer <id>` — inspect the partition failure records |
| An observer is quarantined — why? | `chronicle failed-partitions show <observer> <partition> --detailed`, with attempt history |
| Did this event actually get appended? | `chronicle events get --event-type <type> --event-source-id <id> -e <store> -n <namespace> -o json` (narrow with `--from` and the event filters; `--to` only trims the result locally) and count the returned events. `events tail` returns a position, not a count. Pin `-e`/`-n` explicitly in scripts |
| What is this event's shape in the store? | `chronicle event-types list`, then `chronicle event-types show <type>` |
| Is this projection registered? | `chronicle projections list`, then `chronicle projections show <id>` |
| What does the read model actually hold? | `chronicle read-models get <read-model> <key>`, or `read-models instances` |
| How did one instance get its state? | `chronicle read-models snapshots <read-model> <key>` |
| When was this read model replayed, and which revert containers remain? | `chronicle read-models occurrences <read-model-type>` |
| Who caused this event? | `chronicle identities list` maps the identity on the event to a name; it is scoped to the store and namespace |
| Which events flow in from another store? | `chronicle subscriptions list -e <target-store>` |
| Which closed streams refuse appends? | `chronicle streams closed list` |
| Is a replay or migration still running? | `chronicle jobs list`, then `chronicle jobs get <id>` |
| What does the server itself recommend? | `chronicle recommendations list` |

Classify inspection through `effect=read-only` in `cratis llm-context --topic "<command>"`, not a
remembered allowlist. `chronicle report-error` is cataloged read-only, but opens
a browser issue form; the harness guard deliberately blocks that external UI
action.

`read-models get|snapshots|instances <READ_MODEL>` takes the **Identifier** column
of `read-models list`, not the container name. `events get` accepts `--sequence`,
`--from`, `--to`, `--event-source-id` and `--event-type` (comma-separated
identifiers). `--event-type` filters by identifier only: a `+<generation>` suffix is
accepted but does not restrict generation. It has no limit option, and
`--to` filters locally after the server has answered, so start from a late `--from`
and filter by source or type. Use `-o plain` only to list events. To assert anything about the
events, such as their generation, use `-o json`: each event has `sequenceNumber`,
`eventType`, `generation`, `eventSourceId`, `occurred`, `correlationId`,
`causedBy` and `content`. Table and plain output show no generation.
The catalog recommends `plain` for list commands and `read-models instances`,
and `json` for `show`, `read-models get`, `read-models snapshots` and `auth status`.

## Gate a deployment on named observers

Readiness of the kernel says nothing about whether the application's observers
registered and run. After a deploy, require them by id:

```bash
cratis chronicle diagnose -e <store> -n <namespace> \
  --require-observer <observer-id> --require-observer <other-observer-id>
```

Both `-e` and `-n` must be given explicitly; a context default does not count.
The option cannot be combined with `--all-namespaces` or `--all-event-stores`
(exit 5). Ids match exactly and case-sensitively.

| Observer state | Result |
| --- | --- |
| `Active`, `Replaying` | `Satisfied` |
| Not registered in that store and namespace | `Absent` |
| `Disconnected`, `Suspended`, `Quarantined`, `Unknown`, or the id registered more than once | `Unsatisfied` |
| The observer query failed | `CouldNotCheck` |

A completed `diagnose` report exits 0 only when the server is reachable, every query completed,
no observer is quarantined, no partition has failed and every required observer
is satisfied; any other report exits 3. The command can also end before a report:
exit 5 for invalid options (`--require-observer` without explicit `-e`/`-n` or
with an all-scope flag, `--watch` with non-table output, `--interval` below 1),
and 2 or 4 when the connection or credentials fail. Branch on the code, then read `checksCouldNotRun` (JSON) or
`checks_complete` (plain) to tell an unavailable check from a detected problem.
Suspended or disconnected observers and pending recommendations do not change
the exit code unless the observer is required. `--watch` needs table output and
returns the last sweep's exit code; use one-time mode for scheduled checks.

## Read what comes back

- **A failed partition is not necessarily quarantined.** Eligible failures retry
  automatically under the configured budget; quarantined partitions stop retrying.
  Missing `IsQuarantined` is Unknown, not healthy. A stale value can mean lag or a
  stopped partition: inspect attempts and observer state rather than guessing.
  Clearing observer quarantine does not clear partition quarantine.
- **Fix the cause before replaying.** Replaying into an unfixed handler fails the
  same way and buries the original error under a newer one.
- **A quarantined observer does not resume by itself.** A quarantine ends when
  an operator clears it, or when the observer is subscribed again — for an
  application observer, when the client reconnects, for example after a
  redeploy. Clearing the quarantine is an explicit operation and the last step,
  not the first. A redeploy that restarts the client can also end the quarantine
  as a side effect, so check the observer's state before and after a redeploy.

Choose [command effects](command-effects.md) only for an explicitly authorized action. Clearing quarantine or retrying can repeat handler effects.
