<!-- cratis-ai-managed: skills/cratis-specifications-isolate-behavior/references/csharp-running.md -->
# Set up and run a C# spec project

## Contents

- Choose the package
- Default project: xUnit
- Run and select
- Skip a fact
- Native runner
- Project switches
- Diagnose slow specs
- Shared resources

Names such as `Shipping.Specs` and `DocumentServer` are illustrative.

## Choose the package

Reference exactly one specification package. Each brings `Cratis.Specifications` (assertions, `Catch`, analyzers). If the project also references `Cratis.Specifications` directly, keep it on the same version as the framework package or remove it.

| Package | Also reference | Use when |
| --- | --- | --- |
| `Cratis.Specifications.XUnit.v3` | `xunit.v3.mtp-off`, `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` (or the MTP-enabled `xunit.v3`); set `OutputType` to `Exe` | Default for a new spec project |
| `Cratis.Specifications.XUnit` | `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` | The project already runs xUnit v2 |
| `Cratis.Specifications.NUnit5` | `Microsoft.NET.Test.Sdk`, `NUnit3TestAdapter` | The project already runs NUnit 5 |
| `Cratis.Specifications.NUnit` | `Microsoft.NET.Test.Sdk`, `NUnit3TestAdapter` | The project already runs NUnit 4 |
| `Cratis.Specifications.TUnit` | `TUnit` | The project already runs TUnit |
| `Cratis.Specifications.Runner` | Nothing | A suite without a third-party framework; see Native runner |

Follow an existing spec project before choosing, and match the major version of the xUnit or NUnit it already runs. The xUnit packages generate the framework registration, except where the project turns off both the shared lifecycle and readable names or generates no assembly attributes (see Project switches). Where it is generated, remove a hand-written `[assembly: Xunit.TestFramework(...)]`, or the build fails with `CS0579`.

The current packages target `net10.0` and `net11.0` only. Only the spec project has to target one of them; the projects it tests keep their own target frameworks.

## Default project: xUnit

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <IsPackable>false</IsPackable>
    <NoWarn>$(NoWarn);CA1707;CS1591;RCS1213;IDE0051;IDE1006;CA1051</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Cratis.Specifications.XUnit.v3" />
    <PackageReference Include="xunit.v3.mtp-off" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit.runner.visualstudio" />
    <PackageReference Include="NSubstitute" />
  </ItemGroup>
</Project>
```

- Target framework and versions come from the repository's shared build files; skip the `NoWarn` line when they already set it. The list silences underscores in names, public fields, missing docs and "unused" private lifecycle methods.
- Done when the build shows no `CRSPEC` diagnostic and the executable discovers the facts.

## Run and select

Build the affected project once, then run its executable directly. For the default `xunit.v3.mtp-off` project, substitute the actual build output path and fully qualified class name:

```bash
dotnet build path/to/Shipping.Specs --configuration Release
spec='./path/to/Shipping.Specs/bin/Release/<tfm>/Shipping.Specs'
"$spec" -class 'Shipping.for_Tariff.when_pricing_a_parcel'
```

Omit the filter for the full project or use `-method` with the fully qualified fact name. If there is no apphost, launch the built DLL with `dotnet "$spec.dll"` and pass the same arguments. Readable names change the display, not the class and method names used by filters; explicit xUnit display names stay.

- **MTP-enabled `xunit.v3`:** run the executable with its own filters, such as `--filter-class` or `--filter-method`; do not pass the standalone xUnit flags.
- **TUnit or the native runner:** run the executable with that runner's filters. On the .NET 10 and .NET 11 SDKs, `dotnet test` works on these projects only after `global.json` opts in with `"test": { "runner": "Microsoft.Testing.Platform" }` (merged into the existing file, keeping its SDK settings). That setting applies to every test project in the repository, so add it only when all of them run on Microsoft.Testing.Platform; where the repository already has it, use its configured `dotnet test` entry point when required by tooling. In a repository that also has VSTest projects, keep running the executable or `dotnet run --project`, one project at a time.
- **VSTest projects only**, such as a VSTest-hosted NUnit suite: use `dotnet test path/to/Shipping.Specs --no-build --configuration Release --filter 'FullyQualifiedName~Shipping.for_Tariff.when_pricing_a_parcel'` after building that configuration. Keep the test run project-scoped.

## Skip a fact

The framework's own skip with a reason: `[Fact(Skip = "Carrier sandbox is offline")]` with xUnit or the native runner, NUnit's or TUnit's skip attribute otherwise. A class whose facts are all skipped constructs nothing. A skipped fact is visible debt; never use it to hide a failure.

## Native runner

Reference only `Cratis.Specifications.Runner`. The project becomes an executable test application with a generated entry point; add no `OutputType`, `Main`, `Microsoft.NET.Test.Sdk` or adapter.

- A source generator registers every non-abstract, non-generic `Specification` class accessible to the test assembly. Abstract and generic bases run as part of derived classes.
- Facts are `should_*` methods (or `[Fact]` from `Cratis.Specifications`, also with `Skip`); facts and lifecycle methods are parameterless instance methods returning `void`, `Task` or `ValueTask`. Another return type fails the class with a discovery error; `async void` is `CRSPEC0010`.
- Private and protected methods are called without reflection. A method the assembly cannot call on a constructed generic base (`a_context<int>`) falls back to reflection with `CRSPEC0011`, which is not trim or AOT safe; make it `public` or `internal`.
- Classes run in parallel; the facts of a class run concurrently against the shared instance.
- Cancellation stops scheduling new classes; running classes finish their facts, `Destroy` and disposal; unstarted facts are reported skipped. Long-running code observes `SpecificationContext.CancellationToken` (flows across awaits, isolated per class, `CancellationToken.None` outside a class). Cancellation never interrupts running code.
- A teardown failure is its own failed class result, not a failure of a completed fact.

After building, set `spec` to the native runner executable as in Run and select:

```bash
"$spec" --treenode-filter '/*/*/when_pricing_a_parcel/*' --fail-fast
"$spec" --specs-report md specs.md --specs-report github
```

| Option | Effect |
| --- | --- |
| `--treenode-filter '/<assembly>/<namespace>/<class>/<fact>'` | Select by code name; segments take wildcards and alternatives; URL-encode special characters |
| `--filter-uid <uid>` | Select one class or fact by its identifier; other filter types fail instead of running everything |
| `--specs-parallel <n>` | Maximum classes at once; default `CRATIS_SPECS_PARALLEL` or the processor count; `1` runs classes one by one |
| `--specs-sequential-facts` | Run the facts of a class one at a time |
| `--fail-fast` | Stop starting new classes after the first failure |
| `--last-failed-first` | Start with the classes that failed in the previous run |
| `--shard <index>/<count>` | Run one shard; the index is 1-based, such as `2/4`. A class belongs to a shard by a stable hash of its identifier, never by the run cache, so jobs with different caches still run every class exactly once. The cache only orders work inside a shard |
| `--specs-cache <path\|none>` | Run cache of durations and failures; default `.specs-cache` next to the test assembly |
| `--specs-output quiet\|normal\|detailed` | Console detail; default `normal`; `detailed` adds durations, phases and stack traces |
| `--specs-report <kind> [file]` | Report after the run, repeatable: `md <file>`, `json <file>`, `github` (appends to `GITHUB_STEP_SUMMARY`); a write failure never fails the run |
| `--specs-timings` | Record phase timings and show them under each fact |
| `--specs-slow <ms>` | Slow-phase threshold; implies `--specs-timings` |
| `--specs-no-color` | No color; `NO_COLOR` does the same |
| `--report-trx` | Standard TRX report |
| `--no-progress` | Microsoft.Testing.Platform's own option: drops its live progress line; the runner's output and reports are unchanged |

With `dotnet run`, pass these options after `--`: `dotnet run --project Shipping.Specs --configuration Release --no-build -- --shard 2/4`.

## Project switches

MSBuild properties in the spec project. Leave defaults unless a measured need exists; never turn analyzers or the shared lifecycle off to make a build or spec pass.

| Property | Default | Effect |
| --- | --- | --- |
| `CratisSpecificationsSharedLifecycle` | `true` | xUnit only: `false` gives every class a fresh instance per fact. Other packages always share. On xUnit, setting this and `CratisSpecificationsReadableNames` both to `false` also drops the generated test framework registration, so the session never ends: no timings file and no shared-resource stop (on xUnit v2 no slow-phase lines either) |
| `CratisSpecificationsReadableNames` | `true` | `false` keeps the original display names, in every package |
| `CratisSpecificationsAnalyzers` | `true` | `false` removes the Cratis analyzers; `ide` keeps them in IDE design-time builds only. The native runner's generator is unaffected |
| `CratisSpecificationsAssertionFailures` | `true` | xUnit and NUnit: `false` drops the registration that makes failed `Should*` calls throw the framework's own exception |
| `CratisSpecificationsSessionHook` | `true` | NUnit and TUnit: `false` drops the generated session-end hook that stops shared resources and writes the timings file; leave it in |
| `CratisSpecificationsParallelFixtures` | `false` | NUnit only: `true` runs fixtures in parallel; never combine with an assembly-level `Parallelizable` |
| `CratisSpecificationsRuntimeDefaults` | `false` | `true` turns off concurrent GC and dynamic PGO for short runs; explicit SDK properties win |
| `CratisSpecificationsPhaseTimings` | `false` | `true` records phase timings |
| `CratisSpecificationsSlowPhaseThreshold` | `1000` | Milliseconds above which a phase is reported as slow |
| `CratisSpecificationsPhaseTimingsFile` | unset | JSON file receiving every phase timing at session end |
| `CratisSpecificationsSharedResources` | `false` | `true` enables leasing from shared resources |

Readable names without the shared lifecycle on xUnit: set `CratisSpecificationsSharedLifecycle` to `false` and leave readable names on. Edge case: a project gets no generated registration when it generates no assembly attributes (`GenerateAssemblyInfo` is `false`) or sets both switches to `false`. Where such a project needs the Cratis framework, for example to end the session, register it by hand exactly once, with `[assembly: Xunit.TestFramework(typeof(Cratis.Specifications.SpecificationTestFramework))]` on xUnit v3 or `[assembly: Xunit.TestFramework("Cratis.Specifications.SpecificationTestFramework", "Cratis.Specifications.XUnit")]` on xUnit v2. Without generated assembly attributes, that registration alone means the shared lifecycle with the original display names; add `[assembly: ReadableSpecificationNames]` for readable names and `[assembly: PerFactSpecificationLifecycle]` for a fresh instance per fact (names only takes both). With both switches off and assembly attributes generated, the generated per-fact marker still applies, so the hand-written registration keeps a fresh instance per fact.

## Diagnose slow specs

Capture a baseline before changing the harness. Phase timings are off by default and additive when enabled. Using the built `xunit.v3.mtp-off` executable from Run and select:

```bash
report_dir=$(mktemp -d)
time env CRATIS_SPECS_TIMINGS=1 CRATIS_SPECS_TIMINGS_FILE="$report_dir/phases.json" \
    "$spec" -class 'Shipping.for_Tariff.when_pricing_a_parcel' -result-trx "$report_dir/specs.trx" &&
    test -s "$report_dir/phases.json" && test -s "$report_dir/specs.trx"
```

- Save the baseline reports, then collect TRX and phase JSON again after the change in a fresh result directory. For a class-by-class comparison, use the same filter covering the affected classes in both runs (or omit it in both for the full project). On VSTest use `--logger 'trx;LogFileName=specs.trx'` with `--results-directory`; for other executable runners check their supported flags. The phase environment variables apply across adapters.
- Require a fresh, readable phase JSON even on a green run: an unwritable report does not fail the tests. In `phases`, compare `durationMs` and `failed` for setup (`Establish`), action (`Because`) and teardown (`Destroy`). The `owner` (`spec`, `key` or `session`), `specification` or `resourceKey` where present, and `startedUtc` identify the work and when it ran. Only the native runner includes fact durations in phase data.
- Compare TRX `UnitTestResult` durations by class and rank the slow facts. For xUnit, join `testId` to `UnitTest.id` and group by `TestMethod.className`, not the readable test name. With xUnit sharing, setup and teardown run outside the individual facts, so TRX fact totals alone omit that cost. Compare each class's TRX total alongside its phase timings and account for resource startup across classes. Do not equate summed durations with elapsed time when tests run concurrently.
- Record executable wall time separately: startup, discovery and reporting are not phase timings. Keep the machine, runtime, configuration, inputs, filter and concurrency or shards the same. Exclude restore/build time. Compare discovered, passed, failed and skipped counts and the class/fact and skip inventories, not just the totals; investigate differences before claiming a speedup. For the standalone xUnit executable, use `-list full/json` with the same filter in a separate, untimed discovery run.
- Slow-phase lines go to each framework's own channel: xUnit v3, a diagnostic message plus the running test's output; xUnit v2 (`Cratis.Specifications.XUnit`), a diagnostic message only, shown only with `diagnosticMessages` enabled in `xunit.runner.json`; NUnit, `TestContext.Progress`; TUnit, the test output; the native runner, each fact's timing. On both xUnit packages the timings file and the shared-resource stop depend on the generated test framework registration, which ends the session; on xUnit v2 the slow lines depend on it too. Keep at least one of `CratisSpecificationsSharedLifecycle` and `CratisSpecificationsReadableNames` on. The threshold is diagnostic, not a budget. With adapters, use the project timing properties instead of both environment variables if you need a custom threshold: setting both bypasses the project's timing metadata. Fix repeated setup or use a cheaper substitute when it preserves the proof; do not weaken facts to improve the timing.

## Shared resources

Use when many specifications need the same expensive resource, such as a database server. The API (namespace `Cratis.Specifications.Resources`) is experimental and reports `CRSPECEXP01`; opt in with `<NoWarn>$(NoWarn);CRSPECEXP01</NoWarn>`.

```csharp
public sealed class DocumentServer : ISpecificationResource<FreshDatabase>
{
    public async ValueTask Start(CancellationToken cancellationToken) { /* start and wait until ready */ }

    public ValueTask<FreshDatabase> Lease(SpecificationLeaseContext context, CancellationToken cancellationToken) =>
        FreshDatabase.Create(context.LeaseId, cancellationToken);

    public async ValueTask DisposeAsync() { /* stop the server */ }
}

public class when_storing_a_manifest : Specification
{
    FreshDatabase _database;

    async Task Establish() => _database = await SpecificationResources.Lease<DocumentServer, FreshDatabase>();
}
```

| Member | Use |
| --- | --- |
| `ISpecificationResource` | `Start(token)` starts it once; `DisposeAsync()` stops it at session end, last started first |
| `ISpecificationResource<TLease>` | Adds `Lease(context, token)` returning an isolated `TLease : IAsyncDisposable` per specification |
| `await SpecificationResources.Get<T>(token?)` | The started resource, one instance for the session; lazy, started on first request |
| `await SpecificationResources.Lease<T, TLease>(token?)` | An isolated part; requires `CratisSpecificationsSharedResources=true`, else `InvalidOperationException` |
| `Get(() => new T(...))` / `Lease<T, TLease>(() => new T(...))` | Factory for a resource without a parameterless constructor; used only the first time |
| `SpecificationResources.Borrow(instance)` | Share a resource something else owns; never started, stopped or disposed here. Borrow before anything gets that type; a type already registered throws `InvalidOperationException` |
| `SpecificationLeaseContext` | `Specification` type, `DisplayName`, and `LeaseId` unique within the session |
| `[SpecificationResource(MaxConcurrency = 1, Key = "fixed-port")]` | On the resource: `MaxConcurrency` caps leases held at once (default `0`, unlimited; `1` exclusive); `Key` groups resources under one limit (default the resource type; every member declares the same `MaxConcurrency`); `StopTimeoutSeconds` bounds stopping (default 30) |

- Lease only in `Establish` or `Because` (elsewhere it throws `InvalidOperationException`); leases are disposed after `Destroy`, newest first. Do not dispose them yourself.
- Lease from several limited groups in ordinal key order, once per group; otherwise `SpecificationResourceOrderException`.
- A failing `Start` fails every specification asking for the resource (no retry); a failing `Lease` fails only its specification; a failing stop fails the run. Cancelling the token while waiting throws `SpecificationCancelledException`.
- Resources live for one process session; nothing is coordinated across processes or shards. For a class-owned resource, set a field in `Establish`.
