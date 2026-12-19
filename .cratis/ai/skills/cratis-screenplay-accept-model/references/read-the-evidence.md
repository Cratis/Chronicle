<!-- cratis-ai-managed: skills/cratis-screenplay-accept-model/references/read-the-evidence.md -->
# Read the acceptance evidence

## Contents

- Declared gate
- Source gate report
- Specification report
- Diff
- Release baseline
- Target admission

How to read each report the default path produces. Each one proves only what it says.

## Declared gate

A `screenplay.json` at the model root declares the default gate for both CLIs:

```json
{
  "validation": {
    "checks": ["field-origins", "query-keys", "navigation"],
    "warningsAsErrors": true,
    "openQuestions": "fail"
  }
}
```

- A `$schema` member is optional and left out here; point it at the published Screenplay v1 gate schema (`screenplay-v1.schema.json`, linked from the Screenplay tool documentation) so editors validate the file while it is written. The tools apply the same strict shape whether or not it is present.
- Every `validation` member is optional. A missing file or member keeps the default: no opt-in completeness checks, warnings do not fail, no scope, open questions not evaluated. The checks that are on by default, such as `PLAY0533`, still run.

- `validation.checks` — completeness check names, codes or `all` (one item each; comma-separated items are invalid). `all` grows as the tool adds checks; an explicit list pins membership.
- `validation.warningsAsErrors` — `true` makes warnings fail. Omitting the flag on the command line does not turn it off.
- `validation.scope` — default reported scope.
- `validation.openQuestions` — `report` or `fail`.
- Precedence: each explicit option replaces only its own setting, and any `--check` replaces the file's list.
- Refusal: malformed JSON, a duplicate member, an unknown member or check name, or a wrong type is an invalid file; a directory, symbolic link or unreadable file at that path is an unreadable one. Either refuses the run (`screenplay` exits `2`, `cratis screenplay validate` exits `1`), names the path, line and column, and is never treated as missing. `--no-gate-file` is the only bypass.
- People author this file; no tool writes it.

Which file applies: the gate root is the nearest folder, at or above the target folder (for a file target, its parent), that holds `screenplay.json` or a `.screenplay/` folder. The search includes the first folder that holds `.git` and never goes above it. If nothing matches, the starting folder is the root and the defaults apply. A model nested inside another model therefore keeps its own gate, and never inherits the outer one. Imports do not affect the search, and finding a gate does not change which files are compiled. `--print-gate` shows the root and file path that were chosen.

## Source gate report

The two CLIs resolve the same gate settings but do not always reach the same verdict, and they report differently. Read each with its own contract. The unscoped text run of `screenplay <root>` stays the default source evidence: the JSON forms below are for hosts that need structured output, not a replacement for it. Neither is acceptance; the owner decides.

### `screenplay <root> --format json`

Standard output holds exactly one JSON document:

- `gate` — the effective gate: `modelRoot`, `gateFilePath`, and `checks`, `warningsAsErrors`, `scope` and `openQuestions`, each with `value` and `source` (`commandLine`, `file` or `default`). `checks.value` lists the expanded check names, so `all` appears as its members. `gateFilePath` is where the file would be, also when none exists; `source` tells whether a file supplied a value.
- `diagnostics` — the reported diagnostics.
- `openQuestions` — the open-question outcome, `null` when open questions were not evaluated.
- `refusal` — `null` when the requested gate completed; set when it did not. A refused gate file gives `gate: null` and a refusal with `kind` (`invalid` or `unreadable`), `path`, `line`, `column` and `reason`. Any other refusal (invalid arguments, a missing path, an unknown scope, unreadable model notes) has only `kind` and `reason`.
- `exitCode` — the same value as the process exit code.
- `filesCompiled` — the number of documents compiled. `0` gives no source-validation evidence, even with `exitCode` `0`: either the folder holds no `.play` file, or the run was refused, possibly after compiling. Other parts of the gate, such as open questions, can still have been evaluated.

Branch on `exitCode` and `refusal` first. A refusal means the requested gate did not complete; it does not say whether compilation ran. An unknown scope is refused after compiling and its results are discarded (`diagnostics` empty, `filesCompiled` reported as `0`), while unreadable model notes give a refusal next to the completed source diagnostics. So with a refusal, never read `diagnostics`, empty or not, as the gate result. `--print-gate` always prints text and never this document, even with `--format json`.

This document is not interchangeable with the text run. The unscoped text run also checks the visual files that screens reference and reports them as diagnostics; the JSON run leaves that check out. A model can therefore pass `--format json` under `--warnaserror` while the unscoped text run fails. A scoped text run reports only the diagnostics selected for the scope, and that selection does not include the visual file findings. So take the source evidence from the unscoped text run, and use the JSON document to read the gate, the refusal and the source diagnostics. Neither run accepts the revision; that stays the owner's decision.

### `cratis screenplay validate <root> -o json`

Check the exit code first. Standard output holds a summary only in some runs: a plain source failure (exit `5` with no declared gate, checks, scope, open questions or target) writes to standard error only, and an input refused before validation starts (a refused `screenplay.json`, a missing path, an unknown scope) never writes one. Unreadable model notes are different: validation has already run, so the run can exit `1` and still write a summary with `valid` `false`. So tolerate empty standard output, and never read a summary without its exit code. When there is a summary, it reports counts, not the diagnostics themselves; the diagnostics stay on standard error. Optional summary members with no value are left out, not written as `null`. The `gate` object is the exception: `scope.value` and `openQuestions.value` are written as `null` when unset.

- `valid` — whether validation passed.
- `errors` and `warnings` — counts of the reported diagnostics.
- `checks` — the selected completeness check names.
- `completenessStatus` — `ran`, `skipped` or `not requested`, about the opt-in checks only. `not requested` means no opt-in check was selected; the checks that are on by default (such as `PLAY0533`) still run once the source compiles without errors. `skipped` means checks were selected but source errors stopped them from running; `completenessNote` then says why and is otherwise absent. A `skipped` run with no completeness findings proves nothing about completeness: fix the errors and run again.
- `gate` — the same effective gate object as above. With `--print-gate`, `-o json` prints only this object.
- `openQuestions` — the open-question outcome; absent when open questions were not evaluated.

With persisted identities (`.screenplay/identities.json`), a folder target is opened as that workspace: validation compiles the documents the workspace admits, `--executable` binds with its application and document identities, and identity state that cannot be opened refuses with exit `1`. A single `.play` file target is compiled and bound without the catalog beside it, so its source and binding result says nothing about the persisted identities. Open-question evaluation is the exception: when the gate selects a mode, it reads the model notes and can load the persisted identities even for a file target. Validate the model root.

### Exit codes of the two source gates

The two tools use different codes for the same condition. Never read one tool's exit code with the other tool's table.

| Condition | `screenplay` | `cratis screenplay validate` |
| --- | --- | --- |
| Clean | `0` | `0` |
| Errors, promoted warnings, or open questions in `fail` mode | `1` | `5` |
| With `--executable`: the model does not bind, or the target reports error diagnostics | not checked by this command | `5` |
| Unknown `--check` name | `2` | `5` |
| Unknown option | `2` | `5` |
| Invalid `--open-questions` value | `2` | `5` |
| Refused `screenplay.json` | `2` | `1` |
| Missing path, not a `.play` file, or unknown or ambiguous scope | `2` | `1` |
| Unreadable model notes while open questions are evaluated | `2` | `1`, or `5` when validation already failed |
| No `.play` file in the folder | text, no scope: `0` with a notice. `--format json`: `0` with `filesCompiled` `0` and no notice. Neither is evidence. A scope or an open-question mode can still refuse or fail the run | `1` |
| `--executable` when `screenplay.json` declares a `scope` | does not apply | `1` |
| `--executable` together with `--scope` on the command line | does not apply | `-1` (usage error; a POSIX shell shows `255`) |
| Option without its value | `2` | `-1` (usage error; a POSIX shell shows `255`) |
| Unexpected failure | not defined | `10` |

So `1` means "the model has defects" from `screenplay` and "the input was refused" from `cratis screenplay validate`. `--print-gate` exits `0` from both when the gate resolves, even if the model is broken.

## Specification report

`screenplay specs --format json` has `sourceRevision`, `outcome`, `discovered`, `selected`, `executed`, `passed`, `failed`, `unsupported`, `diagnostics`, `planIssues` and `results`. Each result has `address`, `semanticId`, `outcome`, `executionOutcome`, `failures`, and nullable `capability` and `reason`. `executed` excludes unsupported scenarios. `planIssues` lists capability issues even when the selected specifications pass. `sourceRevision` identifies the document bytes only, not identities, notes, the gate or the release baseline.

| Exit | Meaning |
| --- | --- |
| `0` | Every selected specification passed |
| `1` | At least one failed, even if others were unsupported |
| `2` | Invalid arguments, selection or input |
| `3` | The model did not bind (`unbound`, with binding diagnostics and no results), or nothing failed but some execution was unsupported |

## Diff

`screenplay diff --format json` has `before` and `after` (`path`, `sourceRevision`, `persistedIdentities` — whether that input supplied a persisted identity catalog, not whether it was used for matching — and `modelRevision`, `null` when that side has no compiled model) and `difference`:

- `matching`: `identity` when both inputs are folders holding persisted identities for the same application; a declaration that keeps its semantic ID is then recognized as the same declaration rather than a removal plus an addition, though a rename combined with a move to another document can still produce separate `renamed` and `moved` entries. `address` when either input lacks persisted identities, even if the other has them and even across applications; a `.play` file input never has them. A renamed or moved declaration is then not recognized as the same declaration: it usually reads as a removal plus an addition, and if another declaration now holds its old address, the two are compared as one. Two identity folders from different applications do not compare (exit `2`). Confirm continuity with the owner before calling a removal and addition a rename.
- `complete` and `hasSemanticChange`: `true` means a known change exists. `false` is possible only for a complete comparison. `null` means coverage is incomplete. Address matching is always incomplete, even for identical sources, so read the change lists instead of trusting the verdict.
- `beforeExecutable` and `afterExecutable`: whether each side binds. With address matching, if either side does not bind, both sides compare by authoring declaration keys only, without property-level matching, and `sections` reports the gap. Identity matching is not reduced this way.
- `declarations`: added, removed, renamed and moved declarations.
- `members`: changed authored members. Structured members, including validation rules, compare member by member and report `changed`. Only inline code, bodies, content and file references compare by hash and report `opaqueChanged`.
- `events`: property added, removed or retyped, and generation added or removed. `contractBreaking` stays visible even when `generationCovered` is true.
- `enumerations`: changes to the stored numbers of enum members.
- `specifications`: added or removed specifications and changed expected outcomes.
- `dependants`, `identities` and `slices`: direct dependants, identity changes, and changes grouped by slice with their dependent slices.
- `agentExposure`: operations `added` to or `removed` from the agent allowlist, and `scopeChanged` (widened or narrowed) or `descriptionChanged` entries. It has its own `complete` and `hasExposureChange`; the structural verdict ignores it, and a side that fails to compile makes it unknown (`null`), not empty.
- `sections` and `notCompared`: what the comparison could not cover. Read them before concluding.

`diff` exits `0` when it compared and `2` when it could not run, including identity folders from different applications. A change never sets a non-zero exit.

## Release baseline

`screenplay baseline check <ROOT>`: exit `0` means every admitted revision matches. `1` means `BaselinedRevisionChanged` (with the first differing path) or `BaselinedRevisionMissing`. `2` means it could not check, for example missing identities (`PersistedIdentitiesRequired`), an unreadable baseline or a model that does not bind. A missing baseline passes with nothing compared and is distinct from an unreadable one. A malformed baseline is never treated as absent or repaired automatically.

## Target admission

`cratis screenplay validate <ROOT> --executable --target cratis -o json` reports `binding.executable` and `targetAdmission` with `status` (`passed`, `failed` or `skipped`), `diagnostics`, `refusals` (each with `artifact`, `kind` and `codes`) and `implementationGaps` (requirements a person must still implement). The exit code comes from diagnostics only, so exit `0` can still carry refusals and implementation gaps. List every refusal and gap in the review. `skipped` means admission did not run: the model did not bind or `--no-render-admission` was set.
