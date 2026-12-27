<!-- cratis-ai-managed: skills/cratis-screenplay-recover-intent/references/csharp.md -->
# Recover intent: C# reference

## Contents

- Setup
- Observation comparison
- Arc draft diagnostics
- Recovered compliance markings
- Source-derived evidence
- Not supported in this SDK

Names in the examples (a front-desk booking model) are illustrative.

## Setup

- **Observation comparison:** reference the `Cratis.Screenplay` package from a .NET host. Types live in `Cratis.Screenplay.Observations`; the model loader `ComparedModel` lives in `Cratis.Screenplay.Comparison`. The library performs no IO, reads no clock and has no Chronicle dependency: your host supplies every piece of evidence.
- **Source recovery from an Arc application:** the generator is `Cratis.Arc.Screenplay` (options in `ScreenplayOptions`, namespace `Cratis.Arc.Screenplay`); the build-time explorer is `Cratis.Arc.Screenplay.Embedded`, which the `Cratis` metapackage already includes. Both read application source, never stored events, so their output is a draft to review, not observed evidence.

## Observation comparison

Use it when a .NET host already holds event registrations, appends and subscriptions, for example an operator tool or an adapter test. Otherwise use `cratis screenplay conform-namespace`, which builds the same comparison from a Chronicle namespace. It answers one question: do the observed event relationships agree with the candidate model? It does not check payloads, run specifications or prove behavior.

```csharp
using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Observations;

// Candidate model: every .play file under the model root, keyed by its relative path with '/' separators.
var root = "FrontDeskModel";
var sources = Directory.EnumerateFiles(root, "*.play", SearchOption.AllDirectories)
    .ToDictionary(path => Path.GetRelativePath(root, path).Replace('\\', '/'), path => File.ReadAllText(path));
var compilation = ComparedModel.FromSources("FrontDesk", sources).Workspace.Compilation;
if (!compilation.Success)
{
    return; // Report compilation.Diagnostics; never compare a model that has errors.
}

// Evidence the host read itself: events 0-41 of the event log, the whole registry, who appended what.
var roomBooked = new ObservedEventType("RoomBooked", 1);
var snapshot = ObservationSnapshot.Create(
    eventStore: "front-desk",
    @namespace: "main",
    coverage: new("event-log", StartsAtFirstEvent: true, FirstExamined: 0, LastExamined: 41, CapturedTail: 41, Unexamined: []),
    registeredEventTypes: [roomBooked],
    appends: [new(roomBooked, 3)],
    edges: [new(new(ObservedProducerKind.Command, "BookRoom"), roomBooked, 3)],
    unattributedAppends: [],
    consumers: [],
    capturedAt: DateTimeOffset.UtcNow);

var report = ObservationComparison.Compare(compilation.Value!, snapshot);
switch (report.HasDrift)
{
    case true: break;  // Known drift: each Drift finding is an inference to fix or a question to ask.
    case false: break; // Complete comparison without drift. Still not owner acceptance.
    case null: break;  // Inconclusive: read the Unknown findings and report.NotEstablished.
}
foreach (var finding in report.Findings)
{
    Console.WriteLine($"{finding.Outcome} {finding.Kind} {finding.Reason}: {finding.Statement}");
}
File.WriteAllText("observation-report.json", ObservationReportJson.Write(report));
```

### Loading the candidate

- `ComparedModel.FromSources(applicationName, sources)`: compile `.play` texts keyed by portable relative paths. A key that is not a portable relative path ending in exactly `.play` throws `InvalidPortablePlayPath`.
- `ComparedModel.FromWorkspaceExport(ReadOnlySpan<byte> json)`: load the complete canonical workspace export as UTF-8 bytes. Bound the input size; malformed, noncanonical or inconsistent exports are refused. Treats the export's catalog as authoritative.
- `ComparedModel.WithIdentities(workspace)`: treat the loaded workspace's identity catalog as authoritative.
- `ComparedModel.WithoutIdentities(workspace)`: ignore catalog identities for matching without modifying the workspace.
- `ModelComparison.Compare(before, after)`: compare authored structure, not behavior. With two authoritative catalogs it requires the same application identity; otherwise it matches by kind and exact address.
- `.Workspace.Compilation` is a `CompilationResult<SemanticCompilation>`: check `Success` (a value and no error diagnostics), then pass `Value`. Warnings such as an unissued inferred command do not block comparison.

### Snapshot inputs

`ObservationSnapshot.Create` takes every argument; there are no optional ones.

- `eventStore`, `@namespace`: host identifiers for the observed scope.
- `coverage`: one `ObservedSequenceCoverage(SequenceId, StartsAtFirstEvent, FirstExamined, LastExamined, CapturedTail, Unexamined, OccurredFrom, OccurredTo)`. Sequence numbers are inclusive. `Unexamined` lists `ObservedRange(From, To)` gaps you skipped. Null first, last and tail describe an empty sequence. `OccurredFrom`/`OccurredTo` are informational only: convert any time filter into sequence bounds and list skipped ranges as gaps.
- `registeredEventTypes`: the **whole** registry as `ObservedEventType(TypeId, Generation)`, never a sample. For a Chronicle C# client the type id is the `[EventType]` id, which defaults to the class name, and the first generation is 1.
- `appends`: `ObservedAppend(Type, Count)` per event type and generation in the examined range.
- `edges`: `ObservedEdge(Producer, Type, Events)`, attributed to the innermost named producer; `ObservedProducer(Kind, Identifier)` with kind `Command` or `Reaction`.
- `unattributedAppends`: `UnattributedAppend(Type, Count)` with no attributable producer. Any append count the edges do not account for stays unattributed even if you omit it here.
- `consumers`: every registered subscription, including those on other sequences, as `ObservedConsumer(Identifier, Kind, Owner, SequenceId, EventTypes, NextSequenceNumber, LastHandledSequenceNumber)`. Kind is `Reaction`, `Projection`, `Reducer` or `Other`; owner is `Application`, `Platform` or `Unknown`. Supply progress so the comparison can tell whether a consumer reached the tail.
- `capturedAt`: when the host captured the evidence.

Counts are **events**, never command or reaction invocations. `Create` sorts and copies the evidence and throws `InvalidObservationSnapshot` for duplicate keys, negative counts, unpaired or out-of-order examined bounds, bounds after the captured tail, overlapping or out-of-bounds gaps, attribution exceeding append counts, appends without an examined range, overflowing totals and invalid consumer positions or kinds.

### Identity mapping

`ObservationIdentityMap.FromModel(compilation.Value!.Model)` is the default that `Compare` uses when you pass no map:

- Events map by stored name, falling back to the declared name; the current revision is the expected generation, and declared prior revisions are recognized.
- Commands map by name only when the name is unique across the model; duplicates report `AmbiguousIdentity`.
- Reactions get no producer or consumer mapping, because host names belong to the implementation.

Add what the host knows with `With(construct, eventTypeId:, producer:, consumerIdentifier:)`. It returns a new map and leaves omitted mappings unchanged. Take the construct's `SemanticId` from the compiled model; never guess host identities from display addresses.

```csharp
var model = compilation.Value!.Model;
var notify = model.Application.Modules
    .SelectMany(module => module.Features)
    .SelectMany(feature => feature.Slices) // Recurse into feature.Features when features nest.
    .SelectMany(slice => slice.Reactions)
    .Single(reaction => reaction.Name == "NotifyHousekeeping");
var map = ObservationIdentityMap.FromModel(model)
    .With(notify.Id,
        producer: new(ObservedProducerKind.Reaction, "notify-housekeeping"),
        consumerIdentifier: "notify-housekeeping");
var mapped = ObservationComparison.Compare(compilation.Value!, snapshot, map);
```

Use `eventTypeId:` when the host registered an event under a different id than the model's stored name, and a command `producer:` to resolve a duplicate command name. Unmapped observed producers report Unknown. Type-level reaction subscription checks still run without a mapping.

### Coverage and verdicts

- Full scan coverage needs `StartsAtFirstEvent`, `LastExamined` equal to `CapturedTail` and no gaps. An empty sequence counts as fully examined.
- `report.Complete` is true only with full coverage **and** no Unknown findings.
- `report.HasDrift` is true for any known drift (even with incomplete evidence), false only for a complete comparison without drift, and null otherwise. Never turn null into false; the JSON omits it rather than writing false.
- With partial coverage, absence findings become Unknown `PartialCoverage`, except registry findings, because the registry is whole. Presence findings stay drift.
- A missing production is drift only with full coverage, an unambiguous producer mapping, another event attributed to that producer, no unattributed appends of the expected type and an unconditional production (a command without a described handler, a reaction with an event trigger and no predicate or opaque requirement).

### Findings

Each `ObservationFinding` has `Kind`, `Outcome` (`Drift`, `Informational`, `Unknown`, `Excluded`) and a stable `Statement`, plus where known `Reason`, `Construct`, `Address`, `Slice`, `EventTypeId`, `Generation`, `Producer`, `Consumer`, `SequenceId` and `Count`.

- `EventNotRegistered`: drift; the declared current generation is missing from the registry.
- `EventNotAppended`: informational with full coverage, Unknown with partial coverage.
- `UndeclaredEventAppended`: drift, also in a shared namespace.
- `UndeclaredEventRegistered`: informational when nothing of that type was appended.
- `AppendedWithoutRegistration`: informational for historical appends.
- `UndeclaredGeneration`: drift; the generation is in no current or prior revision.
- `UndeclaredEdgeObserved`: drift for a mapped producer appending outside its declared productions; Unknown for an opaque reaction.
- `DeclaredEdgeNotObserved`: drift only under the missing-production conditions above, otherwise Unknown.
- `NoMatchingAppendsWithinCoverage`: informational. It does not mean the producer never ran.
- `ConsumerNotRegistered`, `ConsumerOnOtherSequence`: drift for a missing application reaction subscription; Unknown with partial coverage.
- `ConsumerMismatch`: drift for a mapped subscription mismatch; Unknown for deferred or incomplete consumer evidence; platform consumers are Excluded.
- `ForeignEvent`: excluded; the event contract originates outside this application.
- `NotEstablished`: Unknown; a coverage, attribution, mapping or opaque-behavior limit with no comparable edge.

Unknown reasons: `PartialCoverage`, `ConditionalProduction`, `DescribedHandler`, `OpaqueReaction`, `NonEventTrigger`, `AmbiguousIdentity`, `UnmappedProducer`, `UnmappedConstruct`, `UnattributedEvents`, `ConsumerBehind` (a mapped reaction has not reached the tail, or reported no progress) and `ConsumerKindNotCompared` (projection and reducer consumers are deferred). `PlatformConsumer` explains an exclusion.

### Result views

- `report.Coverage`: store, namespace, sequence coverage, capture time and the appended, attributed and unattributed totals, computed once from the snapshot.
- `report.Slices`: per slice, its event generation counts and registration, its producers' attributed edges with outcome and reason, and its consumer subscriptions with progress. A second slice producing the same event shows only its own attributed count, so never sum slices for totals.
- `report.NotEstablished`: what the comparison cannot establish (payload agreement, behavioral correctness, specification execution, external effects, other sequences, projection and reducer semantics). Carry these into the owner hand-over.
- `ObservationReportJson.Write(report)` returns deterministic JSON (camelCase, string enums, nulls omitted) and `ObservationReportJson.Serialize(report)` its UTF-8 bytes. It is a result format, not an approval and not a transport for event contents.

Observable signals: a declared event that is registered but never appended in a full scan gives Informational `EventNotAppended`; leaving its registration out gives `EventNotRegistered` drift. An `InvalidObservationSnapshot` message names the violated rule, so fix the adapter's evidence rather than the model. Test an adapter with partial coverage, missing attribution and a lagging consumer, not only a clean full scan.

## Arc draft diagnostics

When the application is an Arc application, read each generator diagnostic together with the source member it names. A warning about an omitted behavior means the source and the draft describe different things: write down the original rule, the generated declaration or omission, who resolves it and the check that confirms it. Fix a source build that fails before treating recovered symbols as evidence.

| Code | Meaning | Safe interpretation |
| --- | --- | --- |
| `SP0056` | The generated document compiled but has an unexpected binding error. | Standalone generation withholds the attributable command's productions, leaves them in the C# handler (Warning), prunes what depended on them and verifies the document again. An error it cannot attribute stays in the text as an Error. Embedded generation reports it as Information. A draft that now binds does not contain the withheld decision; a remaining error is a generator defect, not permission to change the business rule. |
| `SP0058` | A value carries only encryption or only audit suppression, or the marking is on a member. | Not a `secret`. Do not treat the missing classification as a decision to disclose the value. |
| `SP0059` | A protected concept occupies an emitted identity position (identifier, event source, `for` destination, stream id or route source), so its `pii`/`secret` annotations were left off everywhere. | The source protection still applies. Ask the owner for a safe address before exporting a workaround; an unclassified string can leak private data into metadata. Verify lookup and subject erasure separately. |
| `SP0061` | A Namespace or Global encryption scope was not stated in executable output. | Bare `secret` reads as Subject scope; do not infer subject-scoped storage. Enable authoring-only output to state the scope. |
| `SP0062` | `[PII]` on a member whose type is not a concept. | Screenplay classifies only concepts; no concept was invented. The value is still personal data. |
| `SP0063` | `[PII]` on a member promoted its concept, so unmarked uses became `pii` too. | Confirm with the owner that every listed use is personal data. |
| `SP0087` | `[PII]` combined with `[Encrypted]`. | Recovered, but Chronicle rejects that combination; the source should use `OperationalSecret`. |
| `SP0088` | Unknown `SpecialCategory` value. | The category is not stated; do not guess it. |

## Recovered compliance markings

Screenplay classifies concepts, so the generator applies markings to the concept type (a member `[PII]` promotes its concept, see `SP0063`). It never infers purpose, subject or retention.

| C# marking on the concept | Recovered Screenplay |
| --- | --- |
| `[PII]` | `pii` |
| `[PII(SpecialCategory = SpecialCategory.Health)]` | `pii special health` |
| `[PII(Criminal = true)]` | `pii criminal` |
| `[Encrypted]` with `[NotAudited]` | `secret` |
| `[Encrypted(EncryptionScope.Namespace)]` or `Global`, with `[NotAudited]` | `secret` plus `SP0061`; authoring-only output states `secret scope namespace` or `secret scope global` |
| `[PII(OperationalSecret = true)]` with `[NotAudited]` | `pii secret` |
| `[Encrypted]` alone, `[NotAudited]` alone, `OperationalSecret` without `[NotAudited]` | no `secret`; `SP0058` |

`[PII]` and `SpecialCategory` are in `Cratis.Chronicle.Compliance.GDPR`, `[Encrypted]` and `EncryptionScope` in `Cratis.Chronicle.ProtectedValues`, and `[NotAudited]` in `Cratis.Arc.Chronicle.Commands`. Keep the source protection until the model and the target realization agree.

## Source-derived evidence

These read code, not behavior; the workflow belongs to `cratis-modeling-trace-existing-behavior`. Treat their output as evidence to review, never as owner acceptance.

- `cratis screenplay generate [PATH]`: draft a model from a solution, project or folder to standard output, or to `--file <FILE>`. A draft with error diagnostics is never written to standard output; pass `--file` to keep it and read the diagnostics for what is missing. For Marten and Critter Stack, `--report-file <PATH>` also writes a JSON report of what the draft includes and leaves out, and `--report` together with `--file` prints it.
- `cratis screenplay conform <MODEL_ROOT> [--project <PATH>]`: compare the candidate with what the code declares. Exits 0 with no blocking findings, 1 with defects, 2 when it cannot look.
- Shared options: `--provider auto|arc|marten|critter-stack` (default `auto`), `--framework <TFM>` (required for multi-targeted projects), `--domain`, `--module`, `--skip-segments <COUNT>`, `--modules-from-namespace-roots`, `--feature-root <PATH>` (Marten and Critter Stack) and `--authoring-only-constructs`.
- Authoring-only output: `ScreenplayOptions.AuthoringOnlyConstructs` (also on `EmbeddedDocumentOptions`, MSBuild `CratisEmbeddedScreenplayAuthoringOnlyConstructs`, CLI `--authoring-only-constructs`) emits constructs that are not yet executable, such as secret scopes. The document then has no executable model (`PLAY0800`), so use it for review, never as the candidate you run.
- Embedded event-model explorer: an Arc application serves a read-only board of its own source-derived model at `/.cratis/event-model/`. With the `Cratis` metapackage, `AddCratis`/`UseCratis` maps it automatically for a Debug build in the Development environment; otherwise call `app.MapCratisEventModel()`. Control it with `builder.Services.AddCratisEventModelViewer(options => ...)`: `Enabled` (`true` exposes it in any build and environment, `false` turns off automatic mapping but not an explicit `MapCratisEventModel` call), `RequireAuthorization`, `AuthorizationPolicy` and `Assemblies`. Set the MSBuild property `CratisEmbeddedScreenplayEnabled` to `false` to stop embedding documents; the metapackage already does so for Release builds. The board shows what the source declares, not what the running system did.

## Not supported in this SDK

- **Reading a snapshot from JSON:** there is no snapshot JSON API; build the snapshot in code from your host's reads.
- **Reading Chronicle directly:** the library has no Chronicle adapter. Use `cratis screenplay conform-namespace`, or read the registry, appends and observers through your host's own authorized access.
- **Payload, event-source identity and causation comparison:** the snapshot has no such fields. Have an authorized operator check addressed history with `cratis chronicle events get` and report only whether a matching fact exists.
- **Projection and reducer consumer semantics:** deferred (Unknown `ConsumerKindNotCompared`); confirm read-model behavior with lineage checks and a sandbox fidelity run.
- **Default reaction identities:** supply them with `ObservationIdentityMap.With`.
- **Classifying a non-concept member as `pii` or `secret`:** introduce a personal-data or secret concept in the candidate and ask the owner to confirm it.
