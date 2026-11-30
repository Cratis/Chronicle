<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/references/diagnostics.md -->
# Diagnose a discovery or binding gap

## Missing type versus missing registration

- **Missing from the discovered set:** inspect `ITypes.DiscoveryMode` (`Unknown`, `Generated`, `Reflected`, or `Explicit`) and `ITypes.Assemblies`. The normal path uses generated providers; reflection is a fallback when no providers are available. Generated contract maps exclude open generic implementations. An assembly can contribute internal types through its own provider; providers emitted by another assembly can reference only accessible types. With a project reference to Fundamentals source, reference the generator as an analyzer in the contributing project instead of editing generated code.
- **Missing assembly:** `TypeDiscoveryDiagnostics.FindMissingContributors(types)` reports referenced assembly names that did not contribute. It doesn't load assemblies and can name libraries that have nothing to discover. For reflected discovery, set any extra package prefixes with `PackageReferencedAssemblies.Instance.AddAssemblyPrefixesToInclude(...)` before building the universe; `Cratis` is included by default. For startup diagnostics, collect the `Cratis.Fundamentals.TypeDiscovery` EventSource with `dotnet-trace`. In a discovery diagnostic test, assert the expected mode and contributing assemblies.
- **Type was found but enumeration throws:** `IInstancesOf<T>` resolves each discovered concrete type with `GetRequiredService`. Check the concrete self-registration and its dependencies. `[IgnoreConvention]` opts out of convention binding, not discovery. Automatic self-binding can skip types such as exceptions or types with primitive or record constructor parameters. When an intentionally excluded implementation still belongs in the set, explicitly bind its concrete type at the appropriate lifetime before convention setup. An interface-only registration won't satisfy the lookup.
- **An injected `IEnumerable<T>` is empty:** that collection sees only registrations for `T`, not the discovery set. The single-implementation convention binds `IFoo` to `Foo` when they share a namespace and there is only one eligible implementation; it is not a substitute for a self-binding for each discovered implementation.

## Multiple hosts or serializer composition

An existing `ITypes` snapshot does not gain late-loaded providers. A later default `AddTypeDiscovery()` call reuses the universe if the generated provider set is unchanged, or creates a new one if the set changed. Check the universe resolved by the host you are testing.

When composing serializers against an existing universe, use `Cratis.Serialization.DerivedTypes.For(types)`. It shares the derived-type registry per `ITypes` instance; separate universes keep separate registries. Do not replace a host's explicit universe with `DerivedTypes.Instance`.
