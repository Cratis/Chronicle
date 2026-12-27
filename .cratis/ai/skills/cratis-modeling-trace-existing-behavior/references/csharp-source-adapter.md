<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/csharp-source-adapter.md -->
# Recover another .NET framework with a source adapter

## Contents

- When to write one
- Packages
- Adapter contract
- Fields typed by enums and other types
- Validators
- Compose and generate
- Where a run stops
- What happened to each fact
- Diagnostics
- Catalog

## When to write one

`cratis screenplay generate` already reads Arc, Marten and Marten with Wolverine. Write a source adapter only when a trusted .NET checkout declares its commands, events, handlers or read models through another framework and you need the same compiler-verified draft from it.

An adapter owns **framework interpretation** only: it reads Roslyn compilations and reports neutral facts with evidence. It never loads a workspace, starts the analyzed application, inspects live infrastructure, builds Screenplay syntax or prints `.play` text. The composition host you write loads the projects, runs the adapters and generates. Adapters are never discovered by package scanning; the host lists each one.

## Packages

| Package | Referenced by | Holds |
| --- | --- | --- |
| `Cratis.Screenplay.Generation.Contracts` | adapter library | neutral facts, identities, evidence, diagnostics |
| `Cratis.Screenplay.Generation.DotNet` | adapter library | Roslyn helpers, source evidence, type shapes, the runner |
| `Cratis.Screenplay.Generation` | composition host | resolution, lowering, printing, compiler verification |
| `Cratis.Screenplay.Generation.DotNet.Vogen` | composition host (optional) | `VogenConceptScreenplayAdapter` for Vogen value objects |

Use one version across the four packages. The analyzed application references none of them. Keep the analyzed framework's runtime packages out of the adapter; match its types by metadata name instead.

## Adapter contract

Implement `IDescribedDotNetScreenplayAdapter`: a `Descriptor`, a cheap `Probe` and an `Analyze`.

```csharp
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

public sealed class AcmeScreenplayAdapter : IDescribedDotNetScreenplayAdapter
{
    const string AdapterVersion = "<your adapter's own version>";
    static readonly AdapterApiCapability _commandApi = new() { Id = "acme.command-declaration" };

    public AdapterDescriptor Descriptor { get; } = new()
    {
        Identity = new AdapterIdentity { Id = "acme", Version = AdapterVersion },
        SourceLanguage = AdapterSourceLanguage.CSharp,
        Category = AdapterCategory.ApplicationFramework,
        RequiredHostCapabilities =
        [
            AdapterHostCapability.AuthoredSource,
            AdapterHostCapability.StableSourceLocations,
            AdapterHostCapability.SemanticAnalysis
        ],
        RequiredApiCapabilities = [_commandApi],
        EmittedFactCapabilities =
        [
            GenerationFactCapability.Artifact,
            GenerationFactCapability.ArtifactMemberDeclaration,
            GenerationFactCapability.ArtifactMemberTypeUse
        ]
    };

    public AdapterProbeResult Probe(DotNetAnalysisContext context)
    {
        var uses = Commands(context).ToArray();
        if (uses.Length == 0) return new AdapterProbeNotApplicable();

        return new AdapterProbeApplicable
        {
            Evidence =
            [
                .. uses.Select(use => new AdapterProbeEvidence
                {
                    Description = "An authored type uses the Acme command attribute",
                    ApiCapability = _commandApi,
                    Source = DotNetSource.RangeForProject(
                        use.Attribute.ApplicationSyntaxReference!.GetSyntax().GetLocation(), use.Project),
                    Subject = use.Project.SubjectForType(use.Type)
                })
            ]
        };
    }

    public AdapterContribution Analyze(DotNetAnalysisContext context, DotNetAdapterOptions options)
    {
        var facts = new List<GenerationFact>();
        foreach (var use in Commands(context))
        {
            var subject = use.Project.SubjectForType(use.Type);
            var evidence = DotNetSource.EvidenceFor(
                use.Attribute, Descriptor.Identity, use.Project, EvidenceStrength.Exact,
                "The authored type has Acme.CommandAttribute");

            var key = new ArtifactKey { Subject = subject, Kind = ArtifactKind.Command };

            facts.Add(new ArtifactFact
            {
                Id = new FactId { Value = $"acme:command:{subject.Value}" },
                Subject = subject,
                Definition = new ArtifactDefinition
                {
                    Key = key,
                    Name = use.Type.Name,
                    File = evidence.Source?.Path,
                    Properties = DotNetTypeShapes.PropertiesOf(use.Type)
                },
                Evidence = evidence
            });
            facts.AddRange(DotNetTypeUseFacts.Emit(use.Type, key, context, evidence));
        }

        return new AdapterContribution { Adapter = Descriptor.Identity, Facts = facts, Diagnostics = [] };
    }

    static IEnumerable<(DotNetProjectCompilation Project, INamedTypeSymbol Type, AttributeData Attribute)> Commands(
        DotNetAnalysisContext context) =>
        from project in context.Projects
        from type in new DotNetArtifactCatalog(project.Compilation).Types
        from attribute in DotNetSource.AuthoredAttributesOf(type, project.AuthoredSyntaxTrees)
        where attribute.AttributeClass is not null &&
              DotNetSubjectIds.MetadataName(attribute.AttributeClass) == "Acme.CommandAttribute"
        select (project, type, attribute);
}
```

Rules the runner enforces:

- **Descriptor:** list every host capability, every exact framework API the probe proves (`RequiredApiCapabilities`) and every fact kind the adapter emits (`EmittedFactCapabilities`). A fact of an undeclared kind rejects the whole contribution.
- **Probe:** cheap, deterministic and semantic. A package reference alone must not make it applicable; give located evidence for each required API capability. Return `AdapterProbeBlocked` with diagnostics when the framework is used but cannot be analyzed safely.
- **Properties:** emit both forms for every artifact. `DotNetTypeShapes.PropertiesOf(type)` gives the artifact its property list; `DotNetTypeUseFacts.Emit(type, key, context, evidence)` adds one member declaration and one exact type use per public readable instance property declared on the type. Generation joins those type uses to concepts that any adapter in the roster declared (for example the Vogen adapter), so a property typed by a value object becomes a concept reference. With the property list alone, such a property stays unbound. Declare `ArtifactMemberDeclaration` and `ArtifactMemberTypeUse` whenever you call `Emit`.
- **Member roles:** pass `roleFor` to `Emit` only when the framework itself marks a property as `ArtifactMemberRoleKind.Identifier` or `EventSourceIdentifier`. Never infer a role from a property name or type.
- **Inherited properties:** both calls read declared properties only. To include base-type properties, pair `PropertiesOf(type, context, DotNetMemberSurfaceScope.Inherited)` with `DotNetTypeUseFacts.EmitWithSurface(type, key, context, evidence, DotNetMemberSurfaceScope.Inherited)`; a mismatched pair raises `GEN0050` and omits the artifact.
- **Analyze:** runs only after an applicable probe. Every fact carries a stable `FactId`, a `SubjectId` and `Evidence`. Read only authored syntax trees; generated source is not authority.
- **Evidence strength:** `Exact` when the source directly and unambiguously declares the fact, `Configured` when framework configuration explicitly establishes it, `Conventional` when a documented framework convention does, `Heuristic` when naming or structure only suggests it. Never raise a guess to `Exact`.
- **Unknowns:** report what cannot be proved as a diagnostic. Never invent an artifact or a relationship.

An adapter that existing hosts call through the earlier `IDotNetScreenplayAdapter` (`Identity`, `CanAnalyze`, `Analyze`) can implement both interfaces over one analysis path; register it with `DotNetAdapterRegistration.ForLegacy` only when it has no descriptor.

## Fields typed by enums and other types

A property typed by an enum or by another authored type stays a plain type name until the adapter nominates that type. Two helpers in `Cratis.Screenplay.Generation.DotNet` do it from the exact source symbol. Call them last in `Analyze`, composites first, because an enum may be used only inside a composite:

```csharp
// contribution holds every fact emitted so far.
// artifacts is a list of KeyValuePair<INamedTypeSymbol, ArtifactKey>, one per emitted artifact.
var declared = contribution.Facts.OfType<ArtifactFact>()
    .Where(fact => fact.Definition.Key.Kind == ArtifactKind.Concept)
    .Select(fact => fact.Subject)
    .ToHashSet();
var closure = DotNetCompositeTypeFacts.EmitForArtifacts(artifacts, declared, context, contribution);

return DotNetEnumConceptFacts.AddTo(context, contribution with
{
    Facts = [.. contribution.Facts, .. closure.Facts],
    Diagnostics = [.. contribution.Diagnostics, .. closure.Diagnostics]
});
```

- **Capabilities:** also declare `ConceptRepresentation` (enums) and `TypeUseBinding` (an artifact that is also used as a field type).
- **Composites** become Screenplay `type` blocks at any depth. One gives way when any adapter declares a concept for the same type. A name shared by two different types (`GEN0098`) or a cycle (`GEN0099`) leaves the type out and keeps its consumers.
- **Enums** become concepts that keep their member numbers. A flags enum, an empty enum and numbers that are not distinct 32-bit integers are refused with a `DOTNETENUM` diagnostic.
- `System.TimeOnly` keeps its plain name and reports `DOTNETFT0001`; the adapter does not map it to Screenplay's `Time` primitive.
- With `ArtifactDeclarationFact` instead of `ArtifactFact`, call `DotNetEnumConceptFacts.AddToAtomic`.

## Validators

Report what the source proves in three separate facts, each with the capability of the same name: `ValidatorDeclarationFact` (the validator and its rules), `ValidatorApplicabilityFact` (the artifact it can validate) and `ValidationActivationFact` (the entry-point method that always runs it). Generation joins them; an adapter never emits `ValidatorApplicationFact`.

- Only a named predicate on one command property, active at every entry point of that command, becomes a `validate` rule. Rules on the whole command, unknown rules and rules active at only some entry points are left out with `GEN0101`. Record them as losses.
- Do not report activation that depends on a condition or a runtime decision. Emit a diagnostic with its source location instead.
- The predicate's logic is not recovered. Read the implementation before describing what the rule means.

## Compose and generate

The host builds one `DotNetProjectCompilation` per project (name, `DotNetProjectRole.Application` or `Specifications`, project path, the Roslyn `Compilation`, the authored syntax trees and a source context from `DotNetSourcePaths.Create`), stops on workspace failures or compilation errors, then runs the roster:

```csharp
var context = new DotNetAnalysisContext([project]);

var snapshot = DotNetAdapterRunner.Run(
    [
        DotNetAdapterRegistration.For(new AcmeScreenplayAdapter()),
        DotNetAdapterRegistration.For(new VogenConceptScreenplayAdapter())
    ],
    context,
    new DotNetAdapterOptions());

var result = new ScreenplayDefinitionGenerator().Generate(
    snapshot,
    new ScreenplayGenerationOptions { Domain = "Ordering" });
```

- `result.Source` is the canonical `.play` text; `result.Application` its syntax tree; `result.Graph` the resolved artifacts and relationships.
- `result.IsSuccess` is false when any diagnostic is an error. Read `result.Diagnostics` even on success: warnings name what was omitted.
- `result.AdapterRun` holds each adapter's outcome and each fact's final disposition.
- To store or compare runs, call `GenerateReport(snapshot, options, new GenerationReportOptions())` instead. It returns the same result as `Definition`, plus `Report` and `CanonicalBytes` (deterministic JSON that links each fact to its declaration or loss). `Report` is null when `Refusals` is not empty. The report format is a preview and changes between versions, so compare a fingerprint only when its `algorithm` and `version` match.
- `DotNetAdapterOptions` places artifacts: `Module` puts every artifact under one module, `FeatureRoot` is the project-relative directory where placement starts, and `NamespaceSegmentsToSkip` drops leading namespace segments from inferred placement.

The draft is a candidate, exactly like one from `cratis screenplay generate`: sort it through the skill's evidence classes before anything is accepted.

## Where a run stops

Each registration ends in one `AdapterRunDisposition`. A run never admits part of a contribution.

| Disposition | Cause |
| --- | --- |
| `RosterRejected` | Duplicate adapter id or an invalid descriptor; nothing ran. |
| `Blocked` | Incompatible Generation version, unsupported language, missing host capability, ambiguous project identity, malformed probe evidence, missing required API evidence, or the probe returned `AdapterProbeBlocked`. |
| `NotApplicable` | The probe found no use of the framework. |
| `ExecutionFailed` | The probe or analysis threw; the diagnostic hides exception detail and machine paths. |
| `ContributionRejected` | A fact was malformed, undeclared, mismatched to the adapter identity or not backed by authoritative source; the whole contribution is dropped. |
| `Admitted` | All facts entered the snapshot. |
| `NotExecuted` | The adapter was not run. |

## What happened to each fact

| `GenerationFactDisposition` | Meaning |
| --- | --- |
| `Lowered` | Contributed directly to emitted Screenplay. |
| `PartiallyLowered` | Structure was emitted but its backend scope meaning was not; an unsupported diagnostic accompanies it. |
| `ProvenanceOnly` | Kept as supporting evidence; added no syntax. |
| `OmittedWithDiagnostic` | Left out; the attached diagnostic says why. |
| `Conflicted` | Took part in an unresolved competing definition. |
| `Unknown` | Before generation ran. |

## Diagnostics

Each `GenerationDiagnostic` has a `Code`, `Severity` (`Information`, `Warning`, `Error`), `Message`, and optional `Source`, `Subject` and `Facts`.

| Prefix | Raised by | React |
| --- | --- | --- |
| `DOTNETADAPTER001`–`010` | the runner | Fix the roster or descriptor: rejected descriptor (001), duplicate id (002), missing host capability (003), rejected probe (004), missing API evidence (005), callback failed (006), rejected contribution (007), unsupported language (008), incompatible Generation version (009), invalid project roster (010). |
| `GEN0001`, `GEN0003`, `GEN0006`–`GEN0008`, `GEN0042` | resolution | Two facts disagree about an artifact, identity, relationship, slice kind or placement. Correct the adapter that over-claims; do not pick a winner in the draft. |
| `GEN0004`, `GEN0038`, `GEN0039`, `GEN0049`, `GEN0058` | lowering | The fact is valid but Screenplay has no form for it yet. Record it as a **not expressible** loss. |
| `GEN0022`–`GEN0032`, `GEN0052`, `GEN0053` | lowering | A fact uses an unknown or undefined kind, strength, phase or role. Fix the adapter; this is not a loss. |
| `GEN0009`, `GEN0043`–`GEN0045`, `GEN0051`, `GEN0055`, `GEN0056` | resolution | Something a fact refers to is missing or incomplete. Emit the missing fact or drop the reference. |
| `GEN0011`–`GEN0021` | concepts | Concept representation, name, attribute or validation rule is conflicting, missing or unsupported. |
| `GEN0033`–`GEN0037`, `GEN0100`, `GEN0104` | specifications | Recovered scenario, step or value conflicts, is invalid or is incomplete. An event source that does not bind to the identity type, or a literal one in a read-model scenario when no recovered fact establishes the producing command's identifier (both `GEN0100`), or a number Screenplay cannot represent exactly (`GEN0104`) omits the whole scenario. |
| `GEN0098`, `GEN0099` | composite types | Two types share a name, or a type contains itself; the type is left out. |
| `GEN0101`–`GEN0103` | validators | A rule has no `validate` form, declarations disagree on a rule, or an adapter emitted a derived validator application. |
| `GEN0040`, `GEN0041` | dispositions | A fact was omitted, or could not be classified. |
| `GEN0059`–`GEN0064` | backend scopes | Unknown, conflicting, ambiguous or unsupported backend scope. |
| `GEN0075`–`GEN0079` | placement | Invalid or conflicting source-owner candidates, no placement resolver, or one slice mixing kinds (`GEN0079` reports the split that was made). |
| `GEN0005`, `GEN0010` | verification | The generated document did not compile, or printing it twice differed. Treat as an adapter or generator defect; never hand-edit the draft to hide it. |

Other `GEN` codes report malformed granular facts (type uses, member roles, method support, diagnostic projection); the message names the fact to fix.

## Catalog

- **`AdapterCategory`:** `ApplicationFramework`, `EventSourcing`, `EventStore`, `Messaging`, `Concepts`, `Validation`, `Integration`.
- **`AdapterSourceLanguage`:** `CSharp`; `SourceIndependent` for an adapter that needs no source, declares no host capabilities and gives no source ranges.
- **`AdapterHostCapability`:** `AuthoredSource`, `StableSourceLocations`, `SemanticAnalysis`, `ProjectReferences`.
- **`ArtifactKind`:** `ApplicationHost`, `Concept`, `CompositeType`, `Command`, `Event`, `ReadModel`, `Document`, `Aggregate`, `Query`, `Projection`, `Reducer`, `Reaction`, `Message`, `Handler`, `Endpoint`, `Response`, `Saga`.
- **`RelationshipKind`:** `Handles`, `Reads`, `Produces`, `Consumes`, `Builds`, `Returns`, `Cascades`, `Publishes`, `SideEffect`, `StartsStream`, `Appends`, `Stores`, `Updates`, `Deletes`.
- **Core fact capabilities:** `Artifact`, `ArtifactPlacement`, `Relationship`, `ConceptRepresentation`, `ConceptAttribute`, `ConceptValidationRule`, `SpecificationScenario`, `SpecificationStep`, `SpecificationValue`. Set `SpecificationStepDefinition.EventSource` when the source test names the identity a step occurs on; it becomes `for <value>`.
- **Granular fact capabilities (edge case):** member declarations, type uses and bindings, member roles, artifact usage, entry points, backend scopes, method execution classification and support, input transfers, source placement candidates, validators and omission diagnostics. Declare one only when the adapter emits that fact kind; start with the core set.
- **Roslyn helpers:** `DotNetArtifactCatalog` (types in a compilation), `DotNetSource` (`AuthoredAttributesOf`, `EvidenceFor`, `RangeForProject`), `DotNetSubjectIds.MetadataName`, `DotNetTypeShapes.PropertiesOf`, `DotNetTypeUseFacts.Emit`, `DotNetConceptFacts.Emit` (a wrapper the framework declares as a value), `DotNetCompositeTypeFacts`, `DotNetEnumConceptFacts`, `DotNetSourcePaths.Create`.
