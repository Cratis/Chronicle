<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/references/csharp-diagnostics.md -->
# Diagnose a discovery or binding gap in C#

## Contents

- Start with what the universe saw
- An implementation is missing from a set
- Enumeration throws
- A plain injected collection is empty
- The naming convention bound the wrong class, or none
- A service has the wrong lifetime
- The generator fails the build
- Several hosts or serializers disagree

First establish whether the type is missing from the universe, then whether it is missing from the container.

## Start with what the universe saw

- Resolve `ITypes` from the host under test and read `DiscoveryMode` and `Assemblies`. Use the instance that the consumer actually gets, not `Types.Instance`.
- The mode should be `Generated`. `Explicit` means the caller passed assembly providers to `AddTypeDiscovery`, so check those providers.
- A universe whose only contributor is `Cratis.Fundamentals` means that no application project ran the generator.
- `TypeDiscoveryDiagnostics.FindMissingContributors(types)` (namespace `Cratis.Types`) returns the project-referenced libraries that contributed nothing. It loads nothing, so a library that has nothing to discover can also appear in the list. Call it from a health check, a startup self-test or a spec.
- Discovery can run before the host has a logger. Watch its event source instead: `dotnet-trace collect --providers Cratis.Fundamentals.TypeDiscovery`. It emits an informational event with the mode and the contributing assemblies, and a warning when only Fundamentals contributed.

## An implementation is missing from a set

- **Its shape:** only concrete, non-generic classes are members. Private types, protected nested types, file-local types, types nested inside a generic type and types declared only in generated source are not discovered. Make the implementation a concrete, non-generic `internal` or `public` class.
- **Duplicate full names:** a type whose full name matches a public type in a referenced assembly is not discovered. A contract whose full name is public in more than one referenced assembly is not mapped. Rename one of the clashing types.
- **Its project lacks the generator:** the `obj` output has no `GeneratedTypeDiscoveryProvider.g.cs`. Add a direct `PackageReference` to `Cratis.Fundamentals`, or reference the generator project explicitly when Fundamentals is consumed as source (see Build setup in [csharp.md](csharp.md)).
- **Its assembly arrived late:** an assembly that was neither loaded nor reachable through references when the universe was built contributes nothing, and a universe never grows. Load plugin assemblies before the host calls `AddTypeDiscovery`. Calling it again after new providers appear builds a new universe, but any `ITypes` captured earlier stays the old one.
- **The universe was captured too early:** `Types.Instance`, or a `Types` you constructed before the providers were registered, misses later providers. Use the container's `ITypes`, or `TypesServiceCollectionExtensions.CurrentTypeUniverse()`.
- **Trimmed or ahead-of-time publish:** an assembly that only discovery reaches, and that no compiled code references, can be trimmed away. Discovery cannot recover it. Keep it with `<TrimmerRootAssembly Include="Contoso.Plugins" />` or a `DynamicDependency` attribute.
- **Explicit universe:** only the assemblies its providers supply are present. `PackageReferencedAssemblies` includes only names that start with a configured prefix (`Cratis` by default). Call `AddAssemblyPrefixesToInclude` before the universe is built.
- **A type from another library:** generated discovery includes another assembly's implementations only through a provider: its own generated provider, when it was compiled with the generator, or a hand-written one. Without one, a referenced assembly whose name starts with `Cratis` adds only binding-only implementations through your project's provider: the public classes the conventions bind. Contract and full-name lookups find them, but an `[IgnoreConvention]` class from it is missing, its types are not in `All`, and the assembly is not listed in `Assemblies`. Aliased references, analyzer or build-task assets and assemblies that depend on Roslyn add nothing. `AddAssemblyPrefixesToInclude` changes none of this, because it configures only `PackageReferencedAssemblies`. To include another library:
  - **Default universe (Arc, or a plain host that calls `AddTypeDiscovery()` without providers):** pass a hand-written provider to `GeneratedTypeDiscoveryRegistry.Register` before type discovery and the conventions run. `AddCratisArc` on an application builder runs them at once; the `IHostBuilder` overload runs them when the host builds its services. A universe built from explicit providers ignores the registry. Register the implementations as themselves unless the provider supplies self bindings (see Explicit universe and custom providers in [csharp.md](csharp.md)).
  - **Plain host only:** call `PackageReferencedAssemblies.Instance.AddAssemblyPrefixesToInclude("Contoso")` before anything initializes that provider, pass `[ProjectReferencedAssemblies.Instance, PackageReferencedAssemblies.Instance]` to `AddTypeDiscovery`, and register the implementations as themselves. The prefix matches the runtime library (package) name, and the provider loads the assembly by that name. Confirm that `DiscoveryMode` is `Explicit` and that `Assemblies` lists the assembly; if it does not, use a hand-written provider. Arc works from the default universe it captures during setup, so this route does not work there.

## Enumeration throws

`IInstancesOf<T>` resolves each discovered type as itself, so a discovered type with no self-registration fails the enumeration. Self binding skips:

- static classes, interfaces and abstract classes
- classes marked `[IgnoreConvention]`
- classes whose namespace begins with `System` or `Microsoft`. This is a plain text prefix, so a namespace such as `SystemHealth` is skipped as well.
- types that derive from `Exception`
- classes with a public constructor that takes a scalar: a number, `string`, `bool`, `char`, `Guid`, a date or time type, `TimeSpan`, or any nullable value
- classes with a public constructor that takes a record. Every concept is a record.

Fix it in one of two ways:

- Change the constructor so that it takes services, for example `IOptions<T>` instead of a raw scalar or concept.
- Register the concrete class as itself, at the lifetime it needs, before the convention setup: `services.AddTransient<DiskSpaceProbe>()`.

Registering only the interface does not satisfy this lookup. If the type is registered but one of its dependencies is not, fix that dependency.

A singleton consumer that enumerates scoped implementations fails under scope validation, which the host enables in Development. Make the consumer transient or scoped, or move to `IImplementationsOf<T>` and resolve each type from the scope of the operation.

## A plain injected collection is empty

`IEnumerable<T>` holds only explicit registrations of `T`. The naming convention adds at most one, and only when exactly one class implements the interface. Inject `IInstancesOf<T>` instead.

## The naming convention bound the wrong class, or none

Binding happens only when all of these hold:

- the interface is named `I` + the class name
- both are in the same namespace
- exactly one type implements the interface, not counting types marked `[IgnoreConvention]`

With a second implementation there is no binding at all. Either mark the extra implementations `[IgnoreConvention]` or register the intended one explicitly. An existing registration always wins, because the convention skips services that are already registered. Make explicit registrations before the convention setup runs: before `AddCratisArc`, or before `AddBindingsByConvention` in a plain host.

To see why, pass a callback, `AddBindingsByConvention(decision => ...)`: each `ConventionBindingDecision` names the service, the implementations observed, the lifetime and a `Reason` (`Registered`, `ExistingRegistration`, `AbstractSkipped` or `Ambiguous`). At build time the generator reports a service omitted because implementations compete as the Info diagnostic `CRTTD001`. To leave `[Obsolete]` types of referenced assemblies out of the generated provider and its convention bindings, set `<CratisTypeDiscoveryExcludeObsolete>true</CratisTypeDiscoveryExcludeObsolete>`; reflection-based discovery ignores it.

## A service has the wrong lifetime

When a class carries both `[Singleton]` and `[Scoped]`, singleton wins wherever Cratis derives the lifetime from the markers, for convention binding and self binding alike, and nothing reports the conflict at build time or at startup. Keep only the marker you intend, or remove both for a transient service. A hand-written provider's binding records are different: each is registered with the lifetime the record declares, whatever markers the class carries. The markers apply only to registrations Cratis adds: a service type the application has already registered keeps that registration and its lifetime. The markers themselves are in Lifetimes and markers in [csharp.md](csharp.md).

## The generator fails the build

The generator skips types nested inside a generic type, and it carries through the experimental-diagnostic identifiers of referenced types. If the generated provider fails on either case, the analyzer that ran is not the one from the `Cratis.Fundamentals` package the project references. Align the two first, for example by removing a stale generator project reference. Never edit or suppress errors in the generated provider.

## Several hosts or serializers disagree

Each container resolves the default universe that existed when it called `AddTypeDiscovery`. Compare `Assemblies` on the `ITypes` that each host actually resolves.

When composing serializers against a specific universe, use `DerivedTypes.For(types)`. It is shared per universe and held weakly, so it does not keep a discarded universe alive, and separate universes keep separate registries. Never replace a host's universe with `DerivedTypes.Instance`.
