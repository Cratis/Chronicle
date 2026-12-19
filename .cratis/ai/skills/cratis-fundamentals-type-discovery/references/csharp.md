<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/references/csharp.md -->
# Type discovery in C#

## Contents

- Build setup
- Host setup
- Act on every implementation
- Dispatch
- Types and the type universe
- Lifetimes and markers
- Explicit universe and custom providers
- Specs
- Diagnostics

Names in the examples (export formats, health probes) are illustrative.

## Build setup

Add a direct `PackageReference` to `Cratis.Fundamentals` in every project that declares implementations. The package carries the generator as an analyzer, so the generator runs only in projects that reference the package directly. A project that gets Fundamentals only through another package contributes nothing.

To see the output, set `<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>` and look for `GeneratedTypeDiscoveryProvider.g.cs` under the project's `obj` folder. Never edit or check in that file.

A project that consumes Fundamentals as source, through a `ProjectReference` to the Fundamentals project, does not get the analyzer. Add the generator project explicitly:

```xml
<ProjectReference Include="<path>/Fundamentals.TypeDiscovery.Generator/Fundamentals.TypeDiscovery.Generator.csproj"
                  OutputItemType="Analyzer"
                  ReferenceOutputAssembly="false" />
```

## Host setup

An Arc host (any `AddCratisArc` or `AddCratisArcCore` call) already registers type discovery, convention binding and self binding. Arc also drops any self-registrations of enums that the convention added. To override a convention binding, register the service before calling `AddCratisArc`.

A plain host registers all three itself, before the container is built:

```csharp
using Cratis.DependencyInjection;

builder.Services
    .AddTypeDiscovery()
    .AddBindingsByConvention()
    .AddSelfBindings();
```

`AddTypeDiscovery` lives in `Microsoft.Extensions.DependencyInjection`. The two convention methods live in `Cratis.DependencyInjection`. Make explicit registrations before these calls. Self binding can register the project's enums as themselves, and the container cannot construct an enum. If container validation rejects one, remove the enum descriptors that the call added.

## Act on every implementation

```csharp
using Cratis.Types;

public interface IHealthProbe
{
    Task<ProbeResult> Check();
}

public class DiskSpaceProbe : IHealthProbe { /* ... */ }
public class QueueDepthProbe : IHealthProbe { /* ... */ }

public class HealthReport(IInstancesOf<IHealthProbe> probes)
{
    public async Task<IEnumerable<ProbeResult>> Run()
    {
        var results = new List<ProbeResult>();
        foreach (var probe in probes)
        {
            results.Add(await probe.Check());
        }
        return results;
    }
}
```

- `IInstancesOf<T>` is an `IEnumerable<T>`. Each enumeration resolves every type again. Call `.ToArray()` once when one operation must reuse the same instances.
- `IImplementationsOf<T>` is an `IEnumerable<Type>`. Use it for attributes, generic arguments or a lookup table, or to resolve each type from the scope of the current operation:

```csharp
public class ProbeCatalog(IImplementationsOf<IHealthProbe> probeTypes)
{
    public IEnumerable<string> Names => probeTypes.Select(_ => _.Name);
}
```

- Never inject `IEnumerable<IHealthProbe>` for the discovered set. It holds only explicit registrations of the interface.

## Dispatch

```csharp
public interface IExportFormat
{
    bool CanHandle(string mediaType);
    string Render(Summary summary);
}

public class Exporter(IInstancesOf<IExportFormat> formats)
{
    public string Export(Summary summary, string mediaType)
    {
        var matches = formats.Where(_ => _.CanHandle(mediaType)).ToArray();
        return matches.Length switch
        {
            1 => matches[0].Render(summary),
            0 => throw new UnsupportedMediaType(mediaType),
            _ => throw new AmbiguousExportFormat(mediaType, matches.Select(_ => _.GetType()))
        };
    }
}

public class UnsupportedMediaType(string mediaType)
    : Exception($"No export format handles '{mediaType}'");
```

`AmbiguousExportFormat` follows the same pattern. Never use `First()` on the matches.

## Types and the type universe

Inject `ITypes` (namespace `Cratis.Types`) for queries that the sets cannot express:

| Member | Use |
| --- | --- |
| `FindMultiple<T>()`, `FindMultiple(Type)` | Implementations of an interface or base class. Pass an open generic definition such as `typeof(IHandle<>)` to match every closed form. |
| `FindSingle<T>()`, `FindSingle(Type)` | The one implementation, or `null` when there is none. Throws `MultipleTypesFound` when there are several. |
| `FindTypeByFullName(string)` | A type by namespace-qualified name, without the assembly name. Throws `UnableToResolveTypeByName` when no type has that name. |
| `All` | Every type a provider defines. Excludes binding-only implementations from referenced `Cratis` assemblies, which contract and full-name lookups still find. |
| `Assemblies` | The assemblies that providers supplied. An assembly that contributes only binding-only implementations is not listed. |
| `DiscoveryMode` | `TypeDiscoveryMode.Generated`, `Explicit`, `Reflected` or `Unknown`. |

Outside a container, call `TypesServiceCollectionExtensions.CurrentTypeUniverse()`. It returns the same instance that `AddTypeDiscovery()` registers. Avoid `Types.Instance`, which is a snapshot taken the first time anything touches it, and avoid `new Types()`, which repeats the build.

For serializers composed against one universe, use `DerivedTypes.For(types)` (namespace `Cratis.Serialization`). It returns one shared registry per universe and holds it weakly. Do not substitute `DerivedTypes.Instance` for a host's own universe.

## Lifetimes and markers

All three markers are in `Cratis.DependencyInjection`. Put them on the implementation class, because a marker on a base class is not inherited.

| Marker | Effect |
| --- | --- |
| none | Transient |
| `[Singleton]` | One instance per container |
| `[Scoped]` | One instance per scope |
| `[IgnoreConvention]` | Excluded from convention and self binding. The class stays discoverable, so register it as itself if an `IInstancesOf<T>` includes it. |

```csharp
[Scoped]
public class TenantQuotaProbe(ITenantContext tenant) : IHealthProbe { /* ... */ }
```

A consumer that enumerates a scoped implementation must be transient or scoped. A `[Singleton]` consumer resolves its set from the root container.

## Explicit universe and custom providers

Pass assembly providers to pin discovery, for example in an isolated test host. The universe then reports `Explicit`:

```csharp
PackageReferencedAssemblies.Instance.AddAssemblyPrefixesToInclude("Contoso");

services.AddTypeDiscovery(
[
    ProjectReferencedAssemblies.Instance,
    PackageReferencedAssemblies.Instance
]);
```

- `ProjectReferencedAssemblies.Instance`: the project-referenced assemblies.
- `PackageReferencedAssemblies.Instance`: package assemblies whose names start with a configured prefix. The default prefix is `Cratis`. Add prefixes before the universe is built.
- `new CompositeAssemblyProvider(first, second)`: combines providers.
- A custom provider implements `ICanProvideAssembliesForDiscovery` with `Assemblies`, `DefinedTypes` and `Initialize()`.

The conventions still register only types from generated providers. Register by hand any implementation that only an explicit universe finds.

`GeneratedTypeDiscoveryRegistry.Register(provider)` adds a hand-written provider to the default universe. If the provider also implements `ICanProvideConventionsForDependencyInjection` (`ConventionServiceBindings` of `ConventionServiceBinding` records and `SelfBindings` of `ConventionSelfBinding` records), the conventions register those bindings too. For trimmed publishing, preserve each implementation's public constructors with `[DynamicDependency(DynamicallyAccessedMemberTypes.PublicConstructors, typeof(...))]` on code that stays in the build. `GeneratedTypeDiscoveryRegistry.EnsureProvidersRegistered()` is needed only before you construct `Types` yourself.

## Specs

- Unit-spec the consumer with `KnownInstancesOf<T>` (namespace `Cratis.Types`): `new KnownInstancesOf<IExportFormat>(csv, json)`, or `new KnownInstancesOf<IExportFormat>()` for the empty case.
- Prove discovery through the real host. Resolve the consumer from the host's service provider, then assert that each expected implementation contributed.
- A discovery spec asserts `types.DiscoveryMode` and that `types.Assemblies` contains the expected assemblies.

## Diagnostics

Read [csharp-diagnostics.md](csharp-diagnostics.md) when an implementation is missing, enumeration throws, a plain collection is empty, the naming convention binds the wrong class, the generator fails the build, or hosts disagree about the universe.
