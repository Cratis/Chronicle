<!-- cratis-ai-managed: skills/cratis-screenplay-accept-model/references/csharp.md -->
# Acceptance evidence in a .NET host

## Contents

- Check folder source diagnostics
- Open a model root
- Compare two revisions
- Check released event revisions
- Project the agent allowlist
- Check generated values against their rules
- Run one specification
- Honour the declared gate (edge case)

Use these in-process APIs only when a .NET tool or test must compute acceptance evidence itself. The Screenplay CLI remains the default; it runs the same comparison, baseline check and manifest export. Use `Cratis.Screenplay`; scoped validation also requires `Cratis.Screenplay.Mcp`. Names in the examples are illustrative.

## Check folder source diagnostics

This source-diagnostics gate compiles the folder as one application. It does not replace the CLI acceptance gate. This console entry point accepts a folder and an optional case-sensitive dotted scope:

```csharp
using System;
using System.Linq;
using Cratis.Screenplay.Completeness;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Mcp;

if (args.Length is < 1 or > 2) return 2;
var checks = CompletenessChecks.All;
if (args.Length == 2)
{
    if (!ScopedDiagnostics.TryValidate(args[0], args[1], checks, out var report, out var error))
    {
        Console.Error.WriteLine($"{error.Kind}: {error.Message}");
        return 1;
    }
    foreach (var d in report.Diagnostics) Console.WriteLine($"{d.Severity} {d.Code}: {d.Message}");
    return report.WholeApplicationErrorCount == 0 ? 0 : 1;
}

var compilation = new PlayFileCompiler().CompileFolder(args[0]);
if (!compilation.Sources.Any())
{
    Console.Error.WriteLine("No model sources found.");
    return 1;
}
var result = compilation.Result;
foreach (var d in result.Diagnostics) Console.WriteLine($"{d.Severity} {d.Code}: {d.Message}");
if (!result.Success) return 1;
foreach (var d in ModelCompleteness.Check(result, checks)) Console.WriteLine($"{d.Severity} {d.Code}: {d.Message}");
return 0;
```

**Common mistakes**

- `CompileFolder` is synchronous; `.Result` is the merged compilation, not a task.
- Empty completeness findings do not prove successful compilation: the check skips invalid source. `All` enables opt-in structural checks; their warnings and information do not prove runtime behavior.
- `TryValidate` returning true means the scope resolved, not that it passed. Scoped diagnostics include direct dependents, not all transitive dependents; use whole-application counts for a whole-model gate. Apply any warnings-as-errors policy separately.

## Open a model root

`ScreenplayModelRoot.Open(root)` (namespace `Cratis.Screenplay.Workspaces`) returns a `ScreenplayModelRootOutcome` with `Success`, `Workspace`, `Identities`, `ReleaseBaseline`, `FailureKind` and `Reason`. Expected refusals arrive in `FailureKind`: `PersistedIdentitiesRequired` when `.screenplay/identities.json` is absent, `PendingOperation` while recovery is pending, and `IdentityStateConflict` for a corrupt identity file. Use `ScreenplayModelRoot.OpenForReleaseBaselineCheck(root)` before a release-baseline check. A workspace's `Compilation` is the whole-application semantic compilation, with diagnostics when the source does not bind.

## Compare two revisions

`ModelComparison.Compare(before, after)` (namespace `Cratis.Screenplay.Comparison`) returns the same `ModelDifference` that `screenplay diff --format json` prints. Build each side with `ComparedModel`:

- `ComparedModel.WithIdentities(workspace)` — declares the workspace's identity catalog authoritative for matching.
- `ComparedModel.WithoutIdentities(workspace)` — matches by address rather than semantic ID, without changing the workspace.
- `ComparedModel.FromSources(applicationName, sources)` — compile in-memory sources keyed by file path; always address matching.
- `ComparedModel.FromWorkspaceExport(json)` — a workspace export, with its identities.

Identity matching applies only when both inputs declare persisted identities and belong to the same application. Two such inputs from different applications throw `IncompatibleModelIdentities`. If at least one input does not declare persisted identities, comparison matches by address, even across applications. A renamed or moved declaration is then not recognized as the same declaration: it usually reads as a removal plus an addition, and if another declaration now holds its old address, the two are compared as one. Under identity matching, a declaration that keeps the same semantic ID is recognized as the same declaration, so a rename or move is not reported as a removal plus an addition; a rename combined with a move to another document can still produce separate `DeclarationChangeKind.Renamed` and `DeclarationChangeKind.Moved` entries. Declarations without an assigned ID are compared only by exact kind and authoring address; groups that cannot be compared that way are reported as coverage gaps.

To compare an authored model with one generated from code, build the authored side with `WithIdentities` and the generated side with `WithoutIdentities` or `FromSources`. A generated workspace's automatically allocated catalog does not make its identities authoritative, so this comparison matches by address.

```csharp
using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Workspaces;

var accepted = ScreenplayModelRoot.Open("accepted/helpdesk");
var candidate = ScreenplayModelRoot.Open("candidate/helpdesk");
if (!accepted.Success) throw new InvalidOperationException(accepted.Reason);
if (!candidate.Success) throw new InvalidOperationException(candidate.Reason);

var difference = ModelComparison.Compare(
    ComparedModel.WithIdentities(accepted.Workspace),
    ComparedModel.WithIdentities(candidate.Workspace));

var breaking = difference.Events.Where(change => change.ContractBreaking);
```

`ModelDifference` has `Matching`, `Complete`, `HasSemanticChange` (true for a known change, false only when complete, otherwise null), `BeforeExecutable`, `AfterExecutable`, `Declarations`, `Members`, `Events`, `Enumerations`, `Specifications`, `Dependants`, `Identities`, `Slices`, `Sections`, `NotCompared` and `AgentExposure`. `AgentExposure` has its own `Complete` and `HasExposureChange`; the structural verdict does not include it.

## Check released event revisions

`ReleaseBaseline.Check(workspace, baseline)` returns a `ReleaseBaselineResult` with `Success`, `Kind`, `Violations` (`Kind`, `Event`, `Revision`, `Path`), `Failure` and `Reason`. Pass the outcome of `OpenForReleaseBaselineCheck`:

```csharp
var root = ScreenplayModelRoot.OpenForReleaseBaselineCheck("candidate/helpdesk");
if (!root.Success) throw new InvalidOperationException(root.Reason);

var result = ReleaseBaseline.Check(root.Workspace, root.ReleaseBaseline);
```

`root.ReleaseBaseline.Status` is `absent`, `valid` or `unreadable`. An absent baseline has nothing to compare, so check the status before treating success as release evidence. Admission (`ReleaseBaseline.Admit`) is a release step; use `screenplay baseline admit` for it.

## Project the agent allowlist

`AgentCapabilityManifest.From(workspace.Compilation)` (namespace `Cratis.Screenplay.Agents`) returns an emission with `Manifest`, `Refusal` and `Operation`. `Manifest` is null when `Refusal` is `CompilationErrors`, `NoAgentsBlock` or `DescriptionTooLong` (`Operation` names the entry). `AgentCapabilityManifestJson.Write(manifest)` returns the portable `screenplay-capability-manifest/1` bytes that `screenplay export --format capability-manifest` writes.

## Check generated values against their rules

`RuleConsistency.Check(concept)` (namespace `Cratis.Screenplay.Semantics.Generation`) takes a `SemanticConcept` from the bound model's `Application.Concepts` and returns one `RuleConsistencyResult` per validation rule, in declared order. `Status` is `Proven`, `Refuted` (with a violating `Witness`) or `Unproven` (with a `Reason`). A concept without a `generate` line is checked as a generated UUID. The compiler already reports these outcomes as diagnostics; call this only when a tool needs the per-rule result.

Three neighbouring checks in `Cratis.Screenplay.Semantics` answer different questions; none of them is a proof, and none replaces compiling the whole model:

| Call | Answers |
| --- | --- |
| `SemanticConceptCheck.Check(concept, utcAssessmentYear)` | Is this one concept declaration sound? Takes a `ConceptSyntax` or a `SemanticConcept` (pass null for the current year) and returns `Findings` (code, severity, target), the `Proofs` above, `Support` and `RequiredVersion`. |
| `SemanticValidationRules.Check(concept, value)` | Does this concrete `SemanticValue` satisfy the concept's rules? One `SemanticRuleCheck` per rule with `Status` `Satisfied`, `Failed` or `NotEvaluable` and a `Message`. An overload takes a single rule. |
| `GenerationStrategyCatalog.All` and `Find(name)` | Which generation strategies exist, with their primitives and options. `Find` is case-sensitive and returns null for an unknown name. |

## Run one specification

`new SemanticSpecificationRunner().Run(compilation, specificationId)` (namespace `Cratis.Screenplay.Semantics.Execution`) runs one specification in the reference evaluator against a bound `SemanticCompilation` (a workspace's `Compilation.Value`) and returns `Passed`, `Execution` and `Failures`. It does not select, count or classify `unsupported` scenarios or plan issues; gate acceptance on `screenplay specs --format json`.

## Honour the declared gate (edge case)

The default is the CLI: a host takes its source evidence from the unscoped text run of `screenplay <root>` and its exit code, and runs `screenplay <root> --format json` when it needs the resolved `gate`, the `refusal` and the source diagnostics as data. The JSON run leaves out the screen visual file check, so it does not replace the text run as source evidence. Neither run accepts the revision; the owner does. Use the gate API in `Cratis.Screenplay.Validation` only when a .NET host runs its own checks in process and must apply `screenplay.json` with the same root search and precedence as the CLIs. Never re-implement either.

```csharp
using Cratis.Screenplay.Validation;

var root = ValidationGateRoot.Resolve(target);
var read = noGateFile
    ? new ValidationGateReadResult(root, Path.Combine(root, "screenplay.json"), null, null)
    : ScreenplayValidationGate.Read(root);
var resolution = ValidationGateResolver.Resolve(read, commandLine, noGateFile);
if (resolution.Failure is { } failure)
{
    Console.Error.WriteLine($"{failure.Path}({failure.Line},{failure.Column}): {failure.Kind}: {failure.Reason}");
    return invalidInput;
}

var gate = resolution.Gate!;
```

- `ValidationGateRoot.Resolve(target)` takes a model folder or a file and returns the gate root; with no `screenplay.json` or `.screenplay/` to find, it returns the starting folder.
- `ScreenplayValidationGate.Read(root)` only reads. An absent file gives a null `Declaration` and a null `Failure`; a refused file gives a `Failure` whose `Kind` is `ValidationGateFailureKind.Invalid` or `Unreadable`. Treat a failure as invalid input with the host's own exit code, never as an absent file.
- `commandLine` is a `DeclaredValidationGate` holding only what the user passed explicitly: `Checks`, `WarningsAsErrors`, `Scope` and `OpenQuestions` are all nullable, and null means omitted. An omitted flag must stay null, not `false`, or it overrides a file's `warningsAsErrors: true`.
- Validate each check selection with `CompletenessChecks.TryParse` (namespace `Cratis.Screenplay.Completeness`) before resolving; an unrecognized selection makes `Resolve` throw `InvalidValidationGateSelection`.
- When bypassing the file, do not read it: build a `ValidationGateReadResult` with the root, the file path, a null declaration and a null failure, then resolve with `noGateFile: true`. That is how both CLIs ignore the file, including a refused one.
- The `EffectiveValidationGate` has `ModelRoot`, `GateFilePath`, and `Checks`, `WarningsAsErrors`, `Scope` and `OpenQuestions`, each with a `Value` and a `Source` (`CommandLine`, `File` or `Default`). `Checks.Value` holds expanded check names. The gate only states what to check: the host still runs the checks and decides the exit code.
