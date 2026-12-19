<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/screenplay-evidence.md -->
# Screenplay model evidence

## Contents

- How to read this evidence
- Source check and gate
- Completeness checks
- Specifications and obligations
- Lineage and dependencies
- Revision comparison
- Release baseline
- Modeling smells
- Code and rendered output
- Studio board

## How to read this evidence

Everything here is read-only. Rows marked MCP are tools of the `screenplay` MCP server; connecting it is covered by `cratis-screenplay-onboard-workspace`. Each result is a prompt for a review question, never a finding by itself.

Paged MCP tools take `offset` and `limit`. A continuation page must pass `expectedSourceRevision` equal to the `sourceRevision` of the first page, so the pages describe one revision; record that revision in the report. A `scope` names exactly one module, feature or slice, and `document` narrows to one source document.

## Source check and gate

| Command or tool | Use when |
| --- | --- |
| `screenplay <root> --scope <Module>[.<Feature>[.<Slice>]] --warnaserror` | Source-check the examined part and the declarations that reference it; whole-application counts are still reported |
| `screenplay <root> --print-gate` | See the effective gate and where each setting comes from, without compiling; exit 0 says nothing about the model |
| `--no-gate-file` | Ignore the authored gate file, including an invalid one, and check with only the options given |
| `--format json` | Machine-readable diagnostics, open questions, any refusal, the exit code and the gate used |
| `--open-questions report` or `--open-questions fail` | List or gate on the owner's open model questions |
| MCP `diagnostics` | The same diagnostics, with optional `checks`, `scope` and `document` |
| MCP `read-workspace` with `view: executable-diagnostics` | Errors and warnings from compiling the model to its executable form |

An option given on the command line replaces only its own setting in the gate file. Omitting `--warnaserror` does not turn off a gate file that already treats warnings as errors, so read `--print-gate` before reporting what a clean run proves.

An empty `executable-diagnostics` page is not evidence that compilation succeeded; check that the result reports the source map as available. A successful compile does not promise that any target can realize the model.

## Completeness checks

`--check <name>[,<name>]` or `--check all` adds opt-in checks. They run only when the whole application is free of errors; otherwise the run says the completeness checks were skipped, and the MCP result reports its coverage as structure only. An unknown check name is a usage error.

| Check | Reports |
| --- | --- |
| `field-origins` | View fields that nothing supplies |
| `event-consumers` | Events nothing consumes. Specifications do not count as consumers; imported events are exempt; a terminal or externally consumed event is a legitimate result |
| `query-keys` | Query parameters that the view's identity or fields cannot hold |
| `data-bindings` | Screen bindings that disagree with each other or with their query's return |
| `input-surfaces` | Actions with no screen or form that issues the command |
| `navigation` | Screens that cannot be reached |
| `personas` | Personas whose policies gate nothing, and commands, queries or screens that every persona is denied |
| `privilege` | A reaction that runs with elevated roles and is triggered by an event whose producers need fewer roles. A warning names producers that require no role; an information entry names gates the check cannot see into |
| `purposes` | Personal data without a declared purpose, purposes with no basis or never referenced, and special-category or criminal data missing its condition or authorization |
| `enum-pinning` | Information only: an enumeration with no explicit numbers, used in an event property |

Use `privilege` when the question is whether a caller can reach a privileged effect indirectly.

## Specifications and obligations

| Command or tool | Use when |
| --- | --- |
| `screenplay specs <root> [--filter <specification address>] [--format json]` | Run the model's specifications; `unsupported` is not a pass |
| MCP `run-specifications` | MCP form of `screenplay specs` |
| MCP `find-assertion-gaps` | Slices without a specification that declares a `then` assertion |
| MCP `find-specification-obligations` | Per-declaration obligations, met or unmet |

An obligation is met when a matching specification exists. It is a presence check, not a simulation: it does not show that the specification passes, a bare `then error` cannot tell one rule's refusal from another's, and an ambiguous reference does not meet an obligation.

## Lineage and dependencies

| Command or tool | Use when |
| --- | --- |
| `screenplay lineage <address> [<root>] [--direction upstream\|downstream\|both] [--format text\|json]` | See where a property's value comes from and where it goes |
| MCP `trace-lineage` | Paged form of `screenplay lineage` |
| MCP `dependency-graph` with `view: cycles` | Find slices, features or modules that depend on each other in a loop |
| MCP `dependencies` with `direction: incoming` | Find what references one declaration; none means it is an orphan candidate |
| MCP `list-model-notes` | The owner's committed questions, tasks and notes, open by default, by scope or anchor |
| MCP `processing-record` | Per-purpose personal-data inventory with protection mappings and erasure conflicts, when reviewing erasure or privacy |

`dependency-graph` finds cycles only through three relationships: using another part's facts, reacting to them and deciding from them. It reads the model, not code or a running system, so a cycle that exists only in code is invisible to it. Its other views are `edges`, `order`, `unresolved` and `declarations`.

## Revision comparison

| Command or tool | Use when |
| --- | --- |
| `screenplay diff <before> <after> [--format json]` | Compare two revisions; event changes that break stored events are marked `[contract-breaking]` |
| MCP `semantic-diff` | Structural comparison of two revisions without rebinding the workspace |
| MCP `semantic-diff` with `includeAgentExposure: true` | Compare which operations each revision exposes to agents, instead of the structural comparison |

Stored enumeration numbers: an enumeration value is stored as a number, which is its explicit number or, without one, its zero-based position. The diff reports each change:

| Reported change | Meaning for stored history |
| --- | --- |
| Number changed | A member was reordered, inserted or renumbered; stored numbers now mean a different member |
| Member removed | Stored numbers for it no longer resolve |
| Number reused | A removed member's number now names another member. A rename by position looks the same as removal and reuse |
| Member renamed | Both sides are explicitly numbered and the number is kept; not proof that consumers treat the two names alike |
| Not comparable | The comparison could not be resolved. Treat it as unknown, never as unchanged |

An enumeration is flagged as stored when it is reachable from an event property, which is not proof that a value was ever persisted. Confirm with the store before reporting broken history.

An agent-exposure comparison reports whether it is complete and whether each side was available. A missing answer on whether exposure changed means unknown, not unchanged.

## Release baseline

| Command or tool | Use when |
| --- | --- |
| `screenplay baseline check <root>` | Confirm admitted released event revisions are unchanged: exit 0 clean, 1 violations, 2 unreadable, refused or could not run |
| `cratis screenplay baseline check <root> -o json-compact` | The same check with `violations`, `failureKind` and `reason`. It reports neither the entry count nor the baseline revision |
| MCP `list-release-baseline` | The baseline's `status`, `revision` and `entries` count, and the admitted event revisions, each `unchanged`, `changed` (with the first differing stored path), `missing` or `unknown` |

The check passes when no baseline exists, because an absent baseline is an empty one. Claim that released contracts are preserved only when all of these hold:

1. `list-release-baseline` reports a `revision` and an `entries` count above zero.
2. It lists the events under review, and each is `unchanged`.
3. The baseline was readable. An unreadable baseline returns a status with no page, which is not an empty verified set.

Otherwise report "no baseline evidence for these events" and compare the revisions directly.

## Modeling smells

MCP `find-modeling-smells` raises information-level questions. They never change the check verdict, even when warnings are treated as errors, and cannot be suppressed per declaration. The thresholds `eventFanOutThreshold` and `propertyFanInThreshold` accept 1 to 200.

| Rule | Prompted by |
| --- | --- |
| `SMELL001` | Event name ending in `Updated`, `Changed`, `Edited`, `Saved`, `Modified`, `Deleted`, `Synced` or `Received` |
| `SMELL002` | Command name starting with the whole word `Update`, `Edit`, `Save`, `Set`, `Manage`, `Get`, `Load` or `Fetch`; `Settle` does not match `Set` |
| `SMELL003` | Event with the same nonempty property set as an event produced by a different command |
| `SMELL004` | Command producing more distinct events than `eventFanOutThreshold` |
| `SMELL005` | Read-model property fed by more distinct events than `propertyFanInThreshold` |
| `SMELL006` | Event property that no projection, reducer, reaction, condition or specification reads |

Limits to state when relying on them:

- `SMELL003` compares property names, types, collection and optional markers. It does not compare descriptions, intent or values.
- `SMELL006` counts any reference as a read. When a reducer rule or a reaction handles the event with a code body, every property of that event counts as read, because the body is not inspected. It skips public contract events and superseded generations. So a clean result does not prove each property is used, and a property read only by code outside the model is still reported.

## Code and rendered output

| Command | Use when |
| --- | --- |
| `cratis screenplay conform <model root> [--project <project>]` | Compare C# source with the model, structure only |
| `cratis render <model> --name <App> --destination <dir> --check` | Check whether committed rendered code is current with the model, without writing |

`conform` reports a verdict of `clean`, `defects-found` or `incomplete`, with findings grouped as missing from the model (blocking), not realized in code, shape mismatch and informational, plus what it could not compare. It needs the .NET SDK and restored packages, and the build may write intermediate files in the project, so run it only on a trusted checkout. Code laid out differently from the model shows up as missing and unrealized, not as equivalent. It never proves behavior.

`render --check` applies only when rendered code is committed beside the model. It plans the render and compares it with the destination: exit 0 current, 6 changes pending, 5 planning failed or publication refused, 9 strict acceptance failed (with `--strict`). Every render also compares the event type ids already in the destination; a changed or unreadable id is refused, which is direct evidence for a stored-identity finding. Baseline warnings do not fail a render, so pair it with the baseline check.

## Studio board

When the model is open in Studio, the board toolbar gives the same evidence visually:

| Board tool | Use when |
| --- | --- |
| Show findings on this board | List compiler errors and model gaps, each with severity, location, why it matters and a suggested fix |
| Storylines | Play a named path step by step to check that a promised outcome is reachable |
| See as a caller | Preview which actions and data each screen offers for a chosen sign-in state, roles and recorded state. It is a preview; the server decides |
| Trace a value | Follow one element's value back through read models, events and commands |

MCP `studio_get_board_findings` with the `applicationId` from `studio_get_structure` returns the findings for all boards, each with code, severity, message and the board, slice and element. A status of `indeterminate` means the check could not run: no finding and no absence of findings can be trusted from that result.
