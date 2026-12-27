---
name: cratis-screenplay-accept-model
description: Use when building a CI gate for whole-model or scoped Screenplay diagnostics, choosing or reading opt-in completeness checks (`--check`, such as unfilled read-model fields or unreachable screens), or when a reviewer must decide whether a Screenplay model revision is accepted for implementation, including gathering the evidence (source gate, specification run, diff against the last accepted revision, released event contracts, open questions, agent allowlist) and recording the owner's decision. Not for changing the model (use cratis-screenplay-edit-workspace), writing specifications (cratis-screenplay-specify-outcome) or handing an accepted slice to a builder (cratis-screenplay-handoff-slice).
compatibility: Requires the Screenplay CLI. The Cratis CLI and the Screenplay MCP server are optional.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-accept-model/SKILL.md -->

# Accept a Screenplay model revision

## Contents

- How acceptance works
- When to use it
- Default path
- Capability catalog
- Judgement rules
- Worked example

## How acceptance works

Acceptance is a recorded decision by the model's owner: this exact revision, with these named outcomes, is what the builder should implement. Tools only produce evidence. No command accepts, and a passing check never stands in for the owner.

The evidence has separate levels. Each level proves only what it says:

| Level | Proves | Produced by |
| --- | --- | --- |
| Valid | Documents parse, merge into one application and pass source checks | `screenplay <root>` |
| Executable | The application binds into an executable semantic model | `screenplay specs` (a model that does not bind reports `unbound`), `cratis screenplay validate --executable` |
| Specified | Selected specifications pass in the reference evaluator | `screenplay specs` |
| Target-admitted | The bundled Cratis planner reports no error diagnostics; refusals and implementation gaps are reported separately and can remain | `cratis screenplay validate --executable --target cratis` |
| Changed | What differs structurally from the last accepted revision | `screenplay diff` |
| Release-safe | Admitted event revisions are unchanged | `screenplay baseline check` |

How the tools behave at runtime:

- They read files from disk, so save editor changes first.
- A folder is one application: all `.play` files below it are merged before references are resolved. A file target includes only that file and its imports, not unimported siblings. Review the model root, not a single file.
- The reference evaluator is deterministic and in memory. It never contacts services or runs attached code. A missing capability reports `unsupported` with a capability and reason, never a pass.
- `diff` is structural. It does not execute specifications, analyse code inside opaque bodies or prove transitive or runtime impact.
- None of these tools proves behaviour on the target, backend authorization or that deployed event identities and subscriptions survived a rename.

## When to use it

| Situation | Use |
| --- | --- |
| Decide whether a revision may go to implementation | This skill |
| The revision needs changes first | `cratis-screenplay-edit-workspace` |
| Outcomes lack specifications or the coverage worksheet is missing | `cratis-screenplay-specify-outcome` |
| An accepted slice must go to a builder | `cratis-screenplay-handoff-slice` (profile `cratis/screenplay`) |
| A quick check while authoring | Run `screenplay <root>` directly; no acceptance is recorded |

## Default path

Names in the examples are illustrative.

1. **Pin what is under review.** Record the model root, the candidate, the baseline (the last accepted revision, if any) and the decision owner (the requesting user unless they name someone else). Pin the candidate as a commit of the whole model root: the `.play` files, `screenplay.json` and the `.screenplay/` folder (identities, notes, release baseline). The `sourceRevision` the tools print hashes document paths and bytes only, so it never identifies an acceptance on its own. Check out baseline and candidate as separate folders (for example `git worktree add`). Compile both with the same Screenplay CLI. How to read each report: [read the evidence](references/read-the-evidence.md).
2. **Source gate on the candidate.** Run `screenplay <candidate> --print-gate` and keep its output with the evidence, then `screenplay <candidate> --warnaserror --open-questions fail`. A `screenplay.json` at the model root also applies; if it declares a `scope`, the report is scoped, so gate the whole application with `--no-gate-file` plus the file's checks and open-questions mode. Exit `0` is clean, `1` means model defects, promoted warnings or open questions, and `2` means the check could not run. No files found is not evidence.
3. **Run the specifications.** Run `screenplay specs <candidate> --format json`. Require `outcome: passed`, `selected` = `executed` = `passed`, and `failed` = `unsupported` = `0`. Check `results[].outcome` for each specification address you rely on. Zero discovered specifications is not coverage.
4. **Diff against the baseline.** If there is a baseline, run `screenplay diff <baseline> <candidate> --format json` and list every changed or removed decision, denial, read, event contract and specification. A baseline that fails to compile is not an empty baseline. With address matching, a side that does not bind reduces the diff to declarations, so say so in the review. If this is the first revision, review the whole model and all its specifications.
5. **Check released event contracts.** If the model has persisted identities (`.screenplay/identities.json`), run `screenplay baseline check <candidate>`. Exit `1` (`BaselinedRevisionChanged` or `BaselinedRevisionMissing`) means a released event changed or disappeared. That is a contract break, not a comment. Without `.screenplay/release-baseline.json` the check exits `0` having compared nothing; report "no released baseline" rather than "release-safe".
6. **Check coverage.** Map every obligation in [coverage obligations](references/coverage-obligations.md) to a specification address, an owner-approved exemption, an open item, a question or a gap. That includes retained behaviour, not only changed behaviour. Require the coverage worksheet from `cratis-screenplay-specify-outcome` before sign-off.
7. **Check the agent allowlist** if the handoff includes an agent capability manifest. See [capability consumption](references/capability-consumption.md).
8. **Delivery gate, before sign-off, if delivery uses the Cratis CLI.** Run `cratis screenplay validate <candidate> --warnings-as-errors --executable -o json` on the whole root. Add `--target cratis` when the bundled Cratis renderer will build it, and list every refusal and implementation gap even when it exits `0`. If `screenplay.json` declares a `scope`, `--executable` refuses with exit `1`: rerun with `--no-gate-file` plus the file's checks and open-questions mode from `--print-gate`. Report the gate you actually reached.
9. **Independent review.** A reviewer in a fresh context who authored nothing in scope reads the evidence. If the author reviews their own work, label it a self-review in the record; the owner decides whether that is enough.
10. **Ask the owner once.** Present all open decisions together, including changed messages and wording, removed rules, contract breaks, `unsupported` results, refusals and implementation gaps. Record model acceptance separately from target readiness, and only for the pinned commit and the outcomes the owner accepted. If told to proceed on assumptions, record them as assumptions and keep acceptance pending.
11. **Recheck before recording.** Confirm the root still matches the pinned commit. If any pinned input changed (documents, identities, notes, gate or release baseline), rerun the affected steps.

For an unfamiliar diagnostic or a binding refusal, [repair the decision, not the severity](references/diagnostic-decisions.md). Never disable a gate to get a clean result.

## Capability catalog

Use the default path unless a line's condition applies.

### Screenplay CLI: source gate (`screenplay [PATH]`)

- `PATH` — a model folder (one application) or a single `.play` file with its imports. Defaults to the current folder.
- `--warnaserror` — warnings in the reported set fail with exit `1`. Use it for acceptance.
- `--check <name>[,<name>]|all` — opt-in completeness warnings, repeatable. A diagnostic code selects its whole check. Checks run only when the application has no source errors and prove structure, not runtime completeness. An unknown name exits `2`. Select the ones that fit the model:
  - `data-bindings` (`PLAY0530`, `PLAY0531`) — screen bindings that disagree with each other or with their query's result. Use when screens bind data.
  - `input-surfaces` (`PLAY0532`) — a command that needs typed input but has no command-bound form or issuing screen in its slice. Use when people must be able to issue every command. `PLAY0533` (nothing issues a command) is on by default.
  - `field-origins` (`PLAY0534`) — a read model with no builder, or a top-level field nothing fills. Use when read models feed queries or screens. Fixes: `cratis-screenplay-declare-slice`.
  - `query-keys` (`PLAY0535`) — a query parameter its read model cannot hold. Use when queries take parameters.
  - `event-consumers` (`PLAY0536`) — an event whose newest generation nothing consumes. Use to find dead events.
  - `navigation` (`PLAY0537`) — a screen no entry point (contribution, navigation item, shell behavior) leads to. Use when the model has screens. Fixes: `cratis-screenplay-model-interaction`.
  - `personas` (`PLAY0574`–`PLAY0576`, `PLAY1143`) — personas whose policies gate nothing, or who are denied every command, query or screen. Use when personas are declared.
  - `privilege` (`PLAY0652`) — a producer of an elevated reaction's trigger event that does not require every system role. Use when reactions run elevated.
  - `enum-pinning` (`PLAY0671`) — an unnumbered enum used by an event property (information). Use before a first release so stored numbers are pinned.
  - `purposes` (`PLAY0602`–`PLAY0606`) — personal or special-category data without a declared purpose, condition, authorization or basis, and unused purposes. Use when the model marks personal data.
- `--scope <Module>[.<Feature>[.<Slice>]]` — report one part and the declarations that directly reference it. Use it to focus a review, never as the acceptance gate.
- `--open-questions report|fail` — report committed open model questions (`model-note.open-question`). `fail` exits `1` while any remain. Tasks and plain notes never gate.
- `--format text|json` — `json` writes one report with `diagnostics`, `openQuestions`, `refusal`, `exitCode` and `gate`.
- `--print-gate` — print the effective gate and each setting's source, then exit `0` without compiling.
- `--no-gate-file` — ignore `screenplay.json` for this run, for example to relax a declared gate once.

### Declared gate (`screenplay.json` at the model root)

`validation.checks`, `warningsAsErrors`, `scope` and `openQuestions`; see Declared gate in [read the evidence](references/read-the-evidence.md).

### Screenplay CLI: other review commands

- `screenplay specs [PATH]` — run specifications in the reference evaluator. `--filter <address>` selects one exact, case-sensitive specification address or printed semantic id (a table address selects all its cases; `<Specification>_<Case>` selects one). State machine, workflow and graph specifications are included. `--format json` gives the machine report. An unknown `--filter` is an error, not an empty pass. See [the specs command](references/specs-command.md).
- `screenplay diff <before> <after>` — structural comparison of two folders or files. `--format json` gives the machine report. Agent exposure is included.
- `screenplay baseline check <ROOT>` — read-only release gate for CI.
- `screenplay baseline admit <ROOT> --release <label>` — at release time, record every current event revision in `.screenplay/release-baseline.json` and commit it. Admission never removes entries or re-admits a changed revision. It requires a model that binds, persisted identities and no pending recovery. Add `--from-esm <file>` to admit an earlier release from its shipped executable model. Admission is a release step, not part of acceptance.
- `screenplay lineage <address> [PATH]` — trace where a command, event or read-model property, or a screen field, comes from and goes to. `--direction upstream|downstream|both` narrows the trace, and `--format json` lists every hop. Exit `0` means a complete trace, `1` means it has breaks, `2` means it could not run.
- `screenplay export [PATH] --format capability-manifest [--output <file>]` — write the explicit agent allowlist (`screenplay-capability-manifest/1`), to standard output when `--output` is omitted. It needs a model that binds and an `agents` block. Compile errors, no block or an over-long operation description emit nothing and exit `1`, and an existing `--output` file is deleted so a stale allowlist never survives. An empty block emits no operations.
- Comparing implementation source or a Chronicle namespace with the accepted model (`cratis screenplay conform`, `conform-namespace`) belongs to `cratis-modeling-trace-existing-behavior`; strict render acceptance (`cratis render --strict`) belongs to `cratis-stage-render-slice` (profile `cratis/stage`).

### Cratis CLI (`cratis screenplay`)

- `validate [PATH]` — the same source gate through the Cratis CLI, which also honours `screenplay.json`. It only reads files, so a clean CI checkout reproduces it. It proves nothing about a running application; `cratis arc commands|queries list --url <url>` reads that.
- `--warnings-as-errors` (alias `--warnaserror`) — warnings fail. Neither spelling is implied.
- `--executable` — also bind the model as rendering would, without planning or writing. This is the binding gate when delivery uses the Cratis CLI. A file-declared `scope` refuses it with exit `1`; bypass the file with `--no-gate-file` and pass its checks and open-questions mode explicitly.
- `--target cratis` — with `--executable`, also run the bundled planner in memory (target admission). Exit status comes from diagnostics; refusals and implementation gaps appear only under `targetAdmission` in JSON. `--name <app>` sets the application name for admission. `--no-render-admission` skips admission even with `--target`.
- `--check`, `--scope`, `--open-questions`, `--print-gate`, `--no-gate-file` — as in the Screenplay CLI.
- `-o json|json-compact` — machine output.
- Exit codes: `0` passed, `5` validation failed (errors, promoted warnings, open questions in fail mode, a model that does not bind, or target error diagnostics), `1` invalid input or not found (including a folder with no `.play` files, a refused `screenplay.json` or a file-declared scope with `--executable`).
- `diff <BEFORE> <AFTER>` — the same structural comparison; `--format text|json`. Exits `0` when it compared, `2` on invalid input or refusal.
- `export` — writes only the executable model; use `screenplay export --format capability-manifest` for the allowlist.
- `baseline check|admit` — the same release-baseline operations, honouring the configured MCP root. These have their own exit codes: `0`, `1` violations, `2` could not run.

### Screenplay MCP server (read-only review tools)

Use these when the review happens inside an MCP session. Continuation tokens: [MCP paging](references/mcp-paging.md).

- `run-specifications` — run all specifications, or select by `specification` address, semantic id or `scope`. It can also run against an unapplied proposal (`proposalId`).
- `semantic-diff` — compare `before` and `after`. Each side is the active workspace, a folder or Git worktree path, or a `workspaceJson` export. `includeAgentExposure` adds allowlist changes. The active workspace is never changed.
- `find-specification-obligations` — per-declaration obligations with stable SPEC rule IDs and met or unmet status. Presence is not execution.
- `find-assertion-gaps` — slices with no specification that asserts a `then` outcome.
- `diagnostics` — paged diagnostics, with the same `checks` selection as `--check`.
- `slice-readiness` — six ordered per-slice steps, each pass, fail or unknown; `specs` runs only with `includeExecution=true`, `stageAdmission` needs matching caller-supplied evidence, `implementations` is always unknown. See [slice readiness](references/slice-readiness.md).
- `find-modeling-smells` — advisory SMELL review prompts. They are never gate failures.
- `list-model-notes` — committed questions, tasks, notes and issue links. `view=findings` gives one `model-note.open-question` finding per open question with its owning address. For the acceptance read, pass `state=all` (the default `open` leaves out orphaned questions whose anchor no longer resolves) and omit `scope`, which hides orphans whatever the state.
- `read-workspace` with `view=executable-diagnostics` — the active workspace's binding diagnostics (`view=diagnostics` gives source diagnostics) without a CLI run.
- `list-release-baseline` — admitted event revisions with `unchanged`, `changed`, `missing` or `unknown` (model does not bind) status. Admission itself is never an MCP operation.
- `workspace-state` — identity, notes and release-baseline state, including interrupted writes.
- `trace-lineage` — the paged equivalent of `screenplay lineage`.
- `read-proposal` with `view` `semantic-diff`, `agent-exposure-diff` or `release-baseline` — the impact of an unapplied proposal before it is applied.

### Library hosts

For in-process checks in a .NET host, read `references/<language>.md` for the project's SDK (`.csproj` → csharp), the in-process acceptance checks; only the project's languages are installed. Other hosts use the CLI or MCP.

## Judgement rules

- Deleting a rule together with its specification leaves a green suite. Only the diff shows the loss.
- A changed expected message or wording that still passes is a business change. The owner must accept the new wording.
- A passing specification witnesses model behaviour in the reference evaluator, not execution on the target.
- A clean scoped check never replaces the whole-application gate.
- A draft accepted for discussion is not executable. Unanswered references can remain in a draft.
- An unknown construct inside a slice surfaces only as Warning `PLAY0029` (the line is skipped), so a run without `--warnaserror` passes. Fix the spelling and confirm that the intended declaration exists.
- A persona's unknown policy (`PLAY0167`) is an error during compilation and binding. Never read it as anonymous access.
- An agent allowlist needs an explicit `agents` block. An empty block exposes nothing. `platform standard` only checks that the block declares `tokens personal`; it never adds operations (`PLAY1260`–`PLAY1262`). A manifest exists only for a model that binds, but it proves neither target admission nor runtime authorization: exposure is not authorization.
- Use a model note for a question the acceptance gate must detect. A source comment is invisible to `--open-questions`.
- If the model must change under review, identify its root and revision first. Re-read stale state rather than replaying a failed edit.
- Render or hand off only after the owner accepts, never on a self-check.
- Model acceptance and target readiness are separate records. An accepted model can still carry target refusals or implementation gaps.

## Worked example

A help-desk model (illustrative) has a command `OpenTicket` with the rule `title not empty message "Title is required"` and the specification `RejectingAnEmptyTitle`. The candidate deletes both. `screenplay specs` on the candidate passes (`1 discovered, 1 selected, 1 executed; 1 passed`), so the suite alone hides the change. The diff against the accepted baseline shows it (excerpt):

```text
Comparing before -> after, matched by address.
Declarations (1):
  Removed Specification HelpDesk.Tickets.Opening.RejectingAnEmptyTitle
Members (1):
  Changed Command HelpDesk.Tickets.Opening.OpenTicket validations
Specifications (1):
  Removed Specification HelpDesk.Tickets.Opening.RejectingAnEmptyTitle
Slices (1):
  Changed HelpDesk.Tickets.Opening (2 declarations)
```

Ask the owner whether an empty title is now allowed. If the owner confirms, record acceptance of that revision with the outcome "an empty title is accepted". If not, send it back through `cratis-screenplay-edit-workspace`. Adding a required property to the event `TicketOpened` would instead show `PropertyAdded … [contract-breaking]` under event contracts. If that revision was released, `screenplay baseline check` also reports it.
