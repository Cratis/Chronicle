<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp-availability.md -->
# Availability in a C# Arc host

## Contents

- Register the engine
- Declare gates
- Grant audiences and suspend parts
- Ask about one part
- Availability manifest file

Availability decides whether a part (module, feature, slice, command or read model) is offered to the current tenant, user or system caller. It is not authorization. Suspension is checked first and wins over every audience grant; then every gate down the part's namespace path must hold. `cratis-screenplay-availability` teaches the declaration language and the model side. Names in the examples are illustrative.

## Register the engine

- `arc.WithAvailability()` (types in `Cratis.Arc.Availability`) adds the command and query gates, the `/.cratis/availability` query, startup validation of the declared blocks, and in-memory audience and suspension sources. Without an Arc builder use `services.AddArcAvailability()`; `services.AddAvailability()` registers only the engine, for a process without Arc's pipelines.
- Replace the in-memory sources when rollout is externally managed. Before Arc registration call `builder.Services.AddSingleton<IAudienceSource, DispatchAudiences>();` and `builder.Services.AddSingleton<ISuspensionSource, DispatchSuspensions>();`. `IAudienceSource.GetGrants` (`Cratis.Arc.Availability.Audiences`) returns the audiences granted to a subject; `ISuspensionSource.GetDecisions` (`Cratis.Arc.Availability.Suspensions`) returns suspend and resume decisions. Invoke the handlers subscribed through each source's `OnChanged` when grants or decisions change, so open sessions decide again.
- The in-memory sources live in one process. With more than one replica, a grant or suspension made on one instance is unknown to the others, so back both sources with state every replica reads. Each replica must also invoke its own `OnChanged` handlers when that shared state changes, whichever instance made the change; otherwise sessions open on the other replicas keep their earlier decision until they decide again.
- A source that cannot answer must throw. The result is then retryable (HTTP 503, `IsRetryable` true), never a refusal.

## Declare gates

```csharp
public class Plus : Audience;
public class Preview : Audience;

public class DataQuality : AvailabilityBlock
{
    protected override IReadOnlyList<AvailabilityTerm> Lines =>
        [For<Plus>(), When.On<Vessel>(v => v.HasReported).IsTrue()];
}

[Available<DataQuality>]
[ProvideContext<Vessel>(nameof(Vessel.ByKey), "arguments.vessel")]
public class FeatureAvailability : AvailabilityScope;

[Command]
[AvailableFor<Plus, Preview>]
public record ResetScore(VesselId Vessel);
```

- A type deriving from `Audience` is an audience named by the type. A type deriving from `AvailabilityBlock` is a named, reusable gate; every entry in `Lines` must hold.
- A type deriving from `AvailabilityScope` gates everything in its namespace and the namespaces beneath it: a module, feature or slice.
- `[AvailableFor<A>]`, `[AvailableFor<A, B>]` or `[AvailableFor<A, B, C>]`: any listed audience opens the line. `[Available<TBlock>]` applies a block. `[AvailableWhen<TCondition>]` applies an `IAvailabilityCondition` class, which can inject services. Every attribute is one line and every line must hold, so two `AvailableFor` attributes need both audiences.
- Inside a block, `For<T>()`, `With<TBlock>()` and `Not<T>()` (negates one audience; an undecidable audience keeps the gate closed) combine with `&`, `|` and parentheses. `&` between different forms equals separate lines; keep `|` within one form. A cycle of blocks is refused at startup.
- `When.On<T>(v => v.Property)` reads a provided read model and compares with `Is`, `IsNot`, `IsTrue`, `In`, `NotIn`, `IsGreaterThan`, `IsAtLeast`, `IsLessThan` or `IsAtMost`. `When.Condition<TCondition>()` uses a condition class. Conditions combine with `&` and `|` inside one `when`.
- `[ProvideContext<T>(query, key)]` provides read model `T` as context value `t` (the type name in camelCase) for the namespace, from the named query keyed by an argument of the command or query. Register an `IReadModelQuery` (`Cratis.Arc.Availability.Context.Providers`) that runs the query; the engine refuses a provided value without one. A required value that is absent fails the decision as retryable. Set `Required = false` to treat it as unknown, which keeps the gate closed.

A refusal returns `IsAuthorized` false with `AuthorizationFailureReason` `NotAvailable` or `Suspended`, HTTP 403. Test that a missing audience, an unmet condition and a suspension each close the gate.

## Grant audiences and suspend parts

Grants and suspensions are runtime data, not declarations. The in-memory sources suit development, specs and a single process; register an instance to reach it:

```csharp
var audiences = new InMemoryAudienceSource();
var suspensions = new InMemorySuspensionSource();
builder.Services.AddSingleton<IAudienceSource>(audiences);
builder.Services.AddSingleton<ISuspensionSource>(suspensions);

await audiences.Grant(AudienceLevel.Tenant, "acme", new AudienceName("Plus"));   // Withdraw removes it
await suspensions.Suspend(AudienceLevel.Tenant, "acme", PartPaths.For(typeof(ResetScore))); // Resume ends it
```

| Type | Shape |
| --- | --- |
| `AudienceLevel` | `Tenant` and `User` take the tenant or user as key; `System` applies to the system caller and takes no key. |
| `AudienceSubject` | `Tenant`, `User`, `IsSystem`, `SystemClientId`: who a source is asked about. |
| `AudienceGrant(Audience, Level)` | One granted audience. A caller's audiences are the union over the three levels. |
| `PartSuspensionDecision(Path, Level, IsSuspended, DecidedAt)` | One suspend or resume decision. The newest decision per level and path wins; a suspension at any level refuses. |
| `AudienceChange(Level, Key)`, `SuspensionChange(Level, Key)` | What a custom source passes to its `OnChanged` handlers. |

- A suspension path is the module, feature and slice joined with `/`, optionally followed by the part's full type name. It covers everything beneath it. `PartPaths.For(type)` builds a part's path; `DiscoveredParts.Entries()` lists every path.
- A grant for an audience no type declares never matches.
- To see every gated part during development, pass `configureEngine: engine => { engine.EnvironmentName = builder.Environment.EnvironmentName; engine.GrantAllDeclaredAudiences = true; }` to `WithAvailability`. It is allowed only in the `Development`, `Local`, `Test` and `Testing` environments; anywhere else startup throws `EnvironmentSwitchRefusedException`. Suspensions still apply.

## Ask about one part

`/.cratis/availability` is an observable query listing the parts that are not available to the caller, each with `name`, `module`, `feature`, `slice` and `reason`. It emits the current answer, then again whenever the answer changes; everything not listed is available. To ask about one part and the data it concerns, pass `part` (the full name of the command type, or of the type declaring the query) and `arguments` (a JSON object). The gate reads them as `arguments.<name>` exactly as it does when executing. The query refuses arguments that are not a JSON object.

From server code, inject the request-scoped `IUnavailableParts`:

```csharp
public class ResetScoreOffer(IUnavailableParts parts)
{
    public async Task<bool> IsOffered(VesselId vessel)
    {
        var arguments = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["vessel"] = vessel.Value };
        var refused = await parts.Get(new PartQuestion(typeof(ResetScore).FullName!, arguments));
        return refused.Count == 0;
    }
}
```

- An empty answer means available, and also that the name is not a known part, so derive the name from the type.
- Arguments are untrusted input. They never grant anything and never replace the tenant or the identity.
- A question carries plain values, while an execution carries the bound command or query. A provided-value key can therefore reach `IReadModelQuery` as a concept on execution and as a primitive on a question; accept both.
- `PartQuestion.From(part, json)` builds a question from JSON text with case-insensitive names and throws `ArgumentException` for anything but an object.
- `Get()` without a question lists every refused part. `OnChanged(handler)` reports that decisions may have changed.
- `AvailabilityNotDecidedException` means retry, never refuse. Use the answer to hide or disable UI; the server still gates execution.

## Availability manifest file

`cratis.availability.manifest.json` (`ManifestFileDocument.FileName`; types in `Cratis.Arc.Availability.ManifestFile`) describes declared availability as data. It holds audiences, blocks, condition names, context values, gated scopes, every command and read model with the gates down its path, and what an operator can suspend. Use it for review tooling and contract tests, never as the runtime decision.

- **At build:** set the MSBuild property `CratisAvailabilityManifest` to an output path, such as `$(MSBuildProjectDirectory)/obj/cratis.availability.manifest.json`. The proxy generator writes the file whenever it runs, which requires `CratisProxiesOutputPath`. It reads assemblies without running them, so it lists only what attributes declare.
- **From the running application:** build the complete picture, including gates registered in code and condition classes. `DiscoveredParts` is in `Cratis.Arc.Availability.Suspensions`.

```csharp
var services = app.Services;
var document = ManifestFileBuilder.Build(
    (ArcAvailabilityGate)services.GetRequiredService<IAvailabilityGate>(),
    services.GetRequiredService<DiscoveredParts>(),
    services.GetRequiredService<AvailabilityCatalog>(),
    services.GetService<IAvailabilityManifest>()?.Current);
File.WriteAllText(ManifestFileDocument.FileName, document.ToJson());
```

- **Evaluate:** `ManifestFileEvaluator` decides a part from a file with the same engine the application uses.

```csharp
var evaluator = new ManifestFileEvaluator(ManifestFileDocument.Parse(json));
var decision = await evaluator.Decide(
    typeof(ResetScore).FullName!,
    ManifestContext.Empty with
    {
        Audiences = ["Plus"],
        Values = new Dictionary<string, object?> { ["vessel"] = new Dictionary<string, object?> { ["hasReported"] = true } }
    });
```

`decision.IsAvailable` and `decision.Reason` give the outcome. Suspension is decided first: a path in `Suspended` covers a part when it equals the part's path (the module, feature and slice that are not empty, then the full name, joined with `/`), is a whole-segment prefix of it, or is its full name. Then every gate down the path must hold. An absent value is unknown and closes the gate; a part the file does not list is available. `ManifestContext` also takes `Tenant`, `User` and `Arguments`; values and arguments never replace tenant or user. `Parse` throws `InvalidDataException` for another format or version, and `Decide` throws it for a condition that is code, which the file lists by name only.
