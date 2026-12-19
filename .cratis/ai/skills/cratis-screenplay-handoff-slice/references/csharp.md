<!-- cratis-ai-managed: skills/cratis-screenplay-handoff-slice/references/csharp.md -->
# Build handoff artifacts in a .NET host

## Contents

- Open the model
- Export the ESM and excerpts
- Include screens
- API description
- UI contract
- Capability manifest
- Read ESM documents strictly
- Read newer minor versions while preserving unknowns
- Evaluate command date comparisons in your own host
- Direct Stage planning

Use the in-process export APIs only when a .NET tool or test must build handoff artifacts itself; the `screenplay` CLI stays the default for export. The export APIs are in `Cratis.Screenplay`. Names in the examples are illustrative.

## Open the model

- `ScreenplayModelRoot.Open(root)` (namespace `Cratis.Screenplay.Workspaces`) opens a model root the way the MCP server does. It requires persisted identities and refuses sources that no longer reconcile with them. For a root without identities, use CLI export.
- `ScreenplayModelRoot.OpenForReleaseBaselineCheck(root)` opens read-only for baseline assessment, retaining identity assignments for removed documents or declarations so missing released event revisions can be reported. Unmapped source files are still refused. Do not use this workspace to author or persist identities.
- Both methods return `ScreenplayModelRootOutcome`. On `Success`, use `Workspace`, the persisted `Identities` and the `ReleaseBaseline` read (`Status`: `absent`, `valid` or `unreadable`; also `Revision`, `Document` and `Reason`). On refusal use `FailureKind` and `Reason`; distinguish identity absence, corrupt state, mapping conflicts and reconciliation failures from a baseline that could not be read.
- `ReleaseBaseline.Check(opened.Workspace, opened.ReleaseBaseline)` assesses the same model revision used for handoff. Inspect `Success`, `Violations`, `Failure` and `Reason`. Report absent as no baseline, unreadable as a failed check, and missing or changed baselined event revisions as violations; a partial check on an unbound model cannot show release safety.
- `ScreenplayWorkspaceSerializer.Deserialize(bytes)` opens a workspace that MCP `export-workspace` produced, identities included. `ScreenplayWorkspaceSerializer.Serialize(workspace)` writes that JSON.
- `workspace.Compilation` has `Success`, `Value` and `Diagnostics`. `Success` is true only when the model binds without errors; then `Value.Model` is the `ExecutableSemanticModel`. Otherwise do not hand off; the CLI exits 1 in the same case.

## Export the ESM and excerpts

- `SemanticModelSerializer.Serialize(model)` (namespace `Cratis.Screenplay.Semantics.Serialization`) returns the canonical ESM bytes.
- `ExecutableSemanticModelScope.Select(model, scope)` (namespace `Cratis.Screenplay.Semantics`) returns the view for a `Module[.Feature…][.Slice]` address and throws `InvalidSemanticModelScope` for no or ambiguous matches. It neither closes over other slices nor revalidates. Use the full model for strict admission and API generation when references cross scope.

```csharp
var opened = ScreenplayModelRoot.Open("help-desk");
if (!opened.Success) throw new InvalidOperationException($"{opened.FailureKind}: {opened.Reason}");

var compilation = opened.Workspace.Compilation;
if (!compilation.Success) throw new InvalidOperationException("The model does not bind; send it back to acceptance.");

var model = compilation.Value!.Model;

File.WriteAllBytes("help-desk.esm.json", SemanticModelSerializer.Serialize(model));
var opening = ExecutableSemanticModelScope.Select(model, "HelpDesk.Tickets.Opening");
File.WriteAllBytes("opening.esm.json", SemanticModelSerializer.Serialize(opening));
```

Write the bytes unchanged. To keep incremental builds quiet, skip the write when the file already holds identical bytes.

## Include screens

- `ExecutableScreens.Admit(workspace)` (namespace `Cratis.Screenplay.Ui`) is the in-process `--screens`. It returns an `ExecutableScreensResult` with `Success`, `Compilation` and `Refusals`. Use `Compilation.Model` on success and report `Refusals` otherwise.
- `ExecutableScreens.Admit(syntax, compilation, utcAssessmentYear)` admits screens for callers that already hold merged application syntax and its semantic compilation. Set the year only for an explicit UTC generation-horizon assessment; omit it to assess the current UTC year. In both overloads, admit against the full model before taking any optional view.

## API description

- `ApiDescription.For(model)` (namespace `Cratis.Screenplay.Api`) describes commands and queries with `ApiConventions.Cratis`: routes under `/api`, and a command named in its route only when its slice declares more than one command. Use the full model for cross-scope operations so read-model shapes are present.
- `ApiDescription.For(model, new ApiConventions(routePrefix, includeCommandNameInRoute))` describes a host with another route prefix, or one that names every command in its route.
- `OpenApiDocument.Write(description)` returns the OpenAPI bytes. `OpenApiDocument.Build(description)` returns the same document as a `JsonObject` to inspect before writing.

## UI contract

- `UiContractBuilder.For(workspace)` builds the contract from the sources. Identities and routes are included only when the workspace has an executable model; otherwise `ModelRevision` is null and the handoff is incomplete.
- `UiContractBuilder.For(model)` reads the contract back from an executable model that holds admitted screens.
- `UiContractBuilder.For(syntax, model, application, extensions)` builds it from a parsed syntax tree, for a tool that already holds one.
- `UiContractBuilder.Select(contract, scope)` keeps the screens of one module, feature or slice. It throws `InvalidSemanticModelScope` when the scope holds no screen.
- `UiContractJson.Write(contract)` returns the contract bytes, and `UiContractJson.Read(bytes)` reads them back.

## Capability manifest

`AgentCapabilityManifest.From(workspace.Compilation)` (namespace `Cratis.Screenplay.Agents`) returns an `AgentCapabilityManifestEmission` with either `Manifest` or a `Refusal`: `CompilationErrors`, `NoAgentsBlock`, or `DescriptionTooLong` with the offending `Operation` (the limit is `AgentCapabilityManifest.MaximumDescriptionLength` Unicode code points). `AgentCapabilityManifestJson.Write(manifest)` returns the bytes. On a refusal, delete any previously written manifest, as the CLI does, so a host never loads a stale allowlist.

## Read ESM documents strictly

`SemanticModelSerializer.Deserialize(bytes)` is the default for every consumer. It verifies canonical form and the `revision`, and throws `InvalidSemanticContract` for malformed, non-canonical, unknown, duplicated or unresolved content, or a revision mismatch.

## Read newer minor versions while preserving unknowns

Use this only in an intermediary that must accept an ESM from a newer minor version and re-emit it unchanged. Everything else reads strictly.

`UnknownPreservingSemanticModelReader.Read(bytes, new EsmAdmissionRange(major, minimumMinor, maximumMinor))` (namespace `Cratis.Screenplay.Semantics.Serialization`) returns an `UnknownPreservingSemanticDocument` or throws `InvalidSemanticContract`. The range names one ESM major that has a frozen baseline, plus an inclusive minor range.

- `languageVersion` and `semanticVersion` must both lie inside the range and be the same pair, and `schemaVersion` must equal the major.
- A registered version pair admits no additions. Unknown members are allowed only in a minor above the highest registered minor of that major.
- The bytes must be canonical, and `revision` must match the hash of the canonical document without that member, with unknowns included. Both are checked before any content is admitted.

What the document holds:

- `CopyBytes()`: the original canonical bytes. `LanguageVersion` and `SemanticVersion`: the wire pair. `Revision`: the verified revision.
- `Model`: the strictly validated known projection, at the highest registered pair not above the wire pair. Classify admission by the wire pair, not by the projection's versions.
- `Unknowns`: one `UnknownEsmMember` per unknown member, with `Path`, `Name`, the `Owner` identity, a `Category` and the opaque `Value`. `IsSecurityRelevant` is true for the `Authorization`, `IdentityMapping`, `Compliance` and `EventStreamRouting` categories; `Unclassified` does not make a member safe.

Keep the bytes, wire pair, revision and unknowns together with the projection. Re-emit the original bytes; never rebuild the document from the projection. Treat unknown values as opaque: do not infer meaning from them or execute them.

The whole document is refused for:

- Versions outside the range, a mismatched pair or schema, or a major with no frozen baseline.
- Noncanonical bytes, including non-NFC text or duplicate members.
- A revision that does not match the canonical payload with the revision member omitted.
- An unknown discriminator, or a dangling reference between known declarations.
- An exceeded bound: 8,388,608 input bytes, container depth 64, 64 unknowns per owner, 1,024 unknowns per document, or 1,048,576 unknown value bytes in total.
- An unknown member name, including names inside opaque objects, that does not start with a lower-case ASCII letter followed by ASCII letters and digits, or that is longer than 64 characters.

Breaches refuse; nothing is truncated to pass. Admission grants no trust, execution or rendering authority. Check the target's own admission separately, and report any degradation or refusal.

## Evaluate command date comparisons in your own host

When your host executes Screenplay commands itself, reuse the reference evaluator's date behaviour from `Cratis.Screenplay.Semantics`. Do not compare date text or copy the logic. These helpers have no clock. `SemanticConditionEvaluator.Evaluate` throws `InvalidSemanticContract` when it reaches a comparison that uses `today`, `now` or `date of` (`and` and `or` can short-circuit past one), and `SemanticDateComparisons.Check` cannot resolve a validation rule's clock operand. Execute any command that declares a `calendar`, or uses `today`, `now` or `date of` anywhere, with `SemanticEvaluator` (namespace `Cratis.Screenplay.Semantics.Execution`) instead. This includes a property-only `date of` reduction such as `date of occurred == dueDate`, and a branch that might be skipped.

1. Authorize the caller first, so an unauthorized caller never sees a property-specific error. Then, before command validation rules and conditions run, call `SemanticDateComparisons.CheckInputs(application, command, inputs)`. It checks participating `DateTime` properties in declaration order and returns `null` or an `Error` `SemanticValidationFailure` (namespace `Cratis.Screenplay.Semantics.Execution`) for the first property whose text value is not an accepted instant. It checks only the first supplied entry for each property, so a valid entry can hide an invalid duplicate; keep your duplicate-input validation. That covers a missing offset or `Z`, an invalid calendar value such as `2026-02-30T00:00Z`, and any other unaccepted spelling. Absent and non-text values are not checked, so keep your general input type validation. The message is `DateTime command property '<name>' requires an explicit offset or Z.` Reject on that failure even if a condition would short-circuit. Check the original text before a deserializer can attach a local offset; never assume UTC.
2. Call `SemanticDateComparisons.Participants(application, command)` once and reuse the map as `dateTypes`.
3. Check each command validation rule with `SemanticDateComparisons.Check(rule, value, dateTypes.GetValueOrDefault(rule.Property))`. Date comparison rules compare chronologically; other rules fall back to the ordinary value-rule check.
4. Evaluate `require` and `produces when` conditions with `SemanticConditionEvaluator.Evaluate(condition, values, dateTypes)`. That form is only for conditions without read operands. If the command declares protected reads, resolve every one of them after authorization and successful property validation and before any requirement runs, even when no requirement references it. Reject missing required state with `Validation` and `<ReadModel> does not exist.`, and keep decide/commit conflict protection. Passing the values as the fourth argument, `reads`, keyed by read name and then by view property ID, only supplies operand values; without it, reaching a read operand fails. Read operands are admitted only in non-date comparisons; neither side of a date comparison can be a read path. Without the `dateTypes` map, text equality is ordinal and ordering non-numeric operands throws `InvalidSemanticContract`.

`Date` compares calendar dates without a time zone. `DateTime` compares UTC instants at tick precision, so different offsets for the same instant are equal. Chronological equality applies only to command comparisons. Specification expectations and read-model keys stay ordinal, and constraints keep their own equality rules (a unique constraint can ignore casing). These APIs do not authorize a caller or execute the command.

## Direct Stage planning

Use this only when embedding Stage. Keep the accepted full `ExecutableSemanticModel` and its capability-admitted `SemanticExecutionPlan` together; the revision must match. `SemanticExecutionPlan.Compile(model)` reports `Success`, `Plan` and `Issues`; the scoped overload can take selected slice identities without pruning the ESM. Do not treat strict ESM admission as target capability admission.

Call `IArtifactRenderPlanner.Plan(request)` (namespace `Cratis.Stage.Contracts.Rendering`) with an `ArtifactRenderRequest` containing the model, plan, resolved `ArtifactRenderProfile` and `ArtifactRenderScope`. Choose application, module, feature or slice with its semantic identity; select at the request, not by passing an excerpt as the model. Planning does not write files. Review diagnostics, implementation gaps and refusals before using the plan; see `cratis-stage-render-slice` for the target workflow.
