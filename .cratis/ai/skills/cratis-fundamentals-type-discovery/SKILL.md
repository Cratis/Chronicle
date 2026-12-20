---
name: cratis-fundamentals-type-discovery
description: Use when a .NET component must act on every implementation of a contract (handler, filter, strategy or provider sets, or a dispatcher picking the one that applies), look types up by contract or full name, set up type discovery and convention-based registration in a host, or diagnose an implementation that discovery misses or cannot resolve. In TypeScript, Go, Kotlin, Java or Elixir, use it to find the explicit alternative, because only C# has a type universe. In Go, also use it to wire, review or debug services in the optional Fundamentals dependency-injection container (`di`), covering lifetimes and scopes, opening scopes from a service through `ScopeFactory`, forwarding an interface to a concrete service, owned versus borrowed cleanup (a value closed twice), and `Build` errors such as a missing key, a cycle or a captive lifetime. Not for deciding which application module may depend on which (use `cratis-application-growth`).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/SKILL.md -->

# Discover implementations

## Contents

- What it is
- When to use it
- How it behaves at runtime
- Default path
- Choose the one implementation that applies
- Capability catalog
- When something is missing

## What it is

When a project is built, a generator that ships in the Fundamentals package records every concrete type in that assembly and every contract it fulfils: the interfaces it implements, its base classes, and the open generic definition behind each closed generic contract. At startup those records become one **type universe**. A consumer asks the universe for the implementations of a contract, as live instances or as types, so adding a class is the whole change; no composition-root list names it.

The same records drive two registration conventions: an interface named after a class (`IThing` → `Thing`) is bound to that class when no other type in the same project implements the interface, and each eligible concrete class is registered as itself. A lifetime marker on the class sets the lifetime for both.

Only the C# SDK has this mechanism. Other SDKs discover their own framework artifacts (events, reactors, commands) by their own means, but none can enumerate the implementations of your contracts; each SDK's reference gives the alternative and the bounds of its artifact discovery. Where an SDK's Fundamentals package ships its own dependency-injection container instead (Go), that reference links to it; it resolves one service per type with a lifetime and a scope, never a set of implementations. Python has no released Cratis SDK: keep an explicit list of implementations in that process instead.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## When to use it

- **Instance set (default):** every implementation must run or be considered, as with filters, validators, providers, fan-out handlers or pipeline steps.
- **Type set:** only the types matter (reading attributes or generic arguments, building a lookup), or the consumer must resolve each type in a scope it owns.
- **Type universe query:** one implementation is expected but may be absent, the contract is an open generic definition, or a type must be found by its full name.

Do not use it when the consumer needs one chosen service. Inject that service's contract instead; the naming convention or an explicit registration binds it. A method that returns values to its caller returns an ordinary collection. An injected plain collection of a contract holds whatever is registered under that contract, explicit registrations and at most one convention binding, not the discovered set. It looks right but silently misses implementations.

## How it behaves at runtime

- **Generated members:** concrete, non-generic classes that generated code can reference. Interfaces, abstract classes and generic classes are not members, and neither are private types, protected nested types, file-local types, types nested inside a generic type or types declared only in generated source. Internal classes are members within their own assembly.
- **Reflected members:** a provider without generated records (the plain providers of an explicit universe, or the reflection fallback) contributes every non-interface, non-abstract type its assemblies define. That includes non-public and generic classes, which an instance set cannot resolve, so filter such a set or register what it must resolve.
- **Closed generic contracts:** generated records key a generic contract only by its open definition, and lookups match keys exactly. A set or query for a closed contract, such as the handlers of one message type, therefore holds only implementations that were also reflected: those the conventions bind and those from reflected providers. Others, for example an ignore-convention class registered by hand, are silently missing. For a complete set, query the open definition and keep the types assignable to the closed contract.
- **Set semantics:** a contract is never a member of its own set, each implementation appears once, and the order means nothing.
- **Contributing assemblies:** an assembly compiled with the generator registers its own provider, which adds its types to all types and the assembly to the contributing assemblies. A project's generator also adds binding-only implementations from some referenced assemblies whose names start with `Cratis` (ordinary runtime references, not analyzers, build tasks, aliased references or assemblies that depend on Roslyn): the public classes it binds by convention or as themselves. Contract and full-name lookups find these, but they enter all types and the contributing assemblies only through a provider of their own assembly, and an ignore-convention class appears only through that provider. Being found is not being resolvable: an instance set resolves each implementation as itself, so one that is bound only under its interface makes enumeration fail. Implementations from any other referenced assembly do not enter generated discovery, and adding a package prefix does not change that. An external interface or base class that a local implementation fulfils is still indexed as its contract and found by full name. To include another assembly's implementations, compile it with the generator or register a hand-written provider that supplies its types. Every contributor must be loaded, or reachable through the references of loaded assemblies, when the universe is built.
- **Universe lifetime:** the default universe is built once for each distinct set of generated providers and shared by every container in the process. If registering discovery again finds new providers, a new universe is built. An existing universe never grows.
- **Instance set enumeration:** the type list is fixed when the set is created. The set keeps the service provider that resolved it: the root container for a singleton consumer, or the operation's scope for a consumer resolved in that scope, even a transient one. Each enumeration resolves every type again, as itself, from that provider. Resolve a scope-bound consumer inside the operation's scope and finish enumerating before the scope ends. Without a marker an implementation is transient, so every enumeration creates new instances; when an operation must reuse them, materialize the set once. Enumeration fails if a discovered type has no registration as itself.
- **Lifetimes:** no marker means transient, the singleton marker means one instance per container, and the scoped marker means one instance per scope. Put the marker on the implementation class itself, because a marker on a base class is not inherited. A singleton consumer's instance set resolves from the root container, so it must not enumerate scoped implementations: scope validation rejects them, and without validation they are silently shared.
- **Conventions never override:** both conventions skip any service that is already registered, and when two projects emit a binding for the same interface, the first one registered wins. Explicit registrations made before the convention setup therefore win; make one whenever the choice of implementation matters.

## Default path

1. Reference the Fundamentals package directly from every project that declares implementations, so the generator runs in that project's build. Done when the build output contains the generated discovery provider; see Build setup in your language reference.
2. Set up the host. An Arc host already registers type discovery, convention binding and self binding. A plain host registers all three itself before it builds its container; see Host setup in your language reference. Done when the consumer resolves.
3. Declare the contract and implement it as concrete, non-generic classes. Leave the marker off when an implementation is cheap and stateless. Mark it singleton only when it is safe to share across scopes and concurrent calls. Mark it scoped when it depends on scoped services.
4. Inject the instance set into the consumer and enumerate it inside the operation. Leave the consumer without a marker, or scoped, whenever any implementation is scoped. Do not register the implementations or the consumer by hand; remove old registrations only after checking that nothing else relies on them. When precedence matters, order explicitly by something the contract exposes.
5. Prove it through the host. Assert that each expected implementation contributes, not just that the iteration completed: an empty set passes a fan-out spec silently. In a unit spec of the consumer, supply a known instance set.

## Choose the one implementation that applies

Give the contract a question each implementation answers, such as "can you handle this format?". Enumerate the instance set and collect the implementations that answer yes:

- **Exactly one:** use it.
- **None:** return a typed not-supported outcome to the caller; an unsupported key is an expected case, not an error.
- **More than one:** fail as a conflict, because two implementations for one key break the contract's invariant. Never take the first, because the order means nothing.

Done when a spec for each supported key observes the chosen output, and a spec for an unsupported key observes the not-supported outcome. See Dispatch in your language reference for a worked example.

## Capability catalog

Consume:

- **Instance set:** enumerates a resolved instance of every implementation of a closed contract. This is the default for acting on all implementations.
- **Type set:** enumerates the implementation types of a closed contract without constructing them. Use it for metadata, or when a long-lived consumer must resolve each type from the scope of the current operation.
- **Known instance set:** a fixed set (empty, or given instances) that replaces discovery in a unit spec.
- **Type universe: all types:** every type a provider defines, including non-implementations. Binding-only implementations from referenced Cratis assemblies are not in it. Use it for custom scans the contract queries cannot express.
- **Type universe: find multiple:** returns the implementations of a contract given as a type: an interface, a base class or an open generic definition. An open generic definition matches implementations of every closed form; query it and filter by assignability for a complete closed generic set.
- **Type universe: find single:** takes the same kinds of contract and returns the one implementation, or nothing when none exists. It fails with *multiple types found* when there is more than one. Use it for an optional single provider.
- **Type universe: find by full name:** finds a type by its namespace-qualified name, without the assembly name. It fails with *unable to resolve type by name* when no type has that name, and with an invalid-operation error when several discovered types share it. Use it to turn a stored or transmitted type name back into a type.
- **Type universe: assemblies:** the assemblies that providers supplied. An assembly that contributes only binding-only implementations is not listed. Use it in diagnostics.
- **Type universe: discovery mode:** one of *generated*, the normal case; *explicit*, when the caller supplied assembly providers; *reflected*, a fallback used only when no generated provider exists, which does not happen while Fundamentals itself is referenced; and *unknown*, when a custom universe implementation does not report a mode.

Register in the host:

- **Type discovery:** registers the shared default universe, the instance set and the type set. Arc registers it; a plain host calls it once.
- **Explicit universe:** type discovery with caller-supplied assembly providers. It always builds its own universe and reports *explicit*. Use it only to pin discovery to a known assembly set, for example in an isolated test host. The available providers are:
  - *project-referenced assemblies*
  - *package-referenced assemblies*, which include only names with configured prefixes (Cratis by default, and more can be added before the universe is built)
  - *composite*, which combines providers
  - a custom provider that supplies assemblies, their defined types and an initialization step

  The conventions still register only generated-provider types, so register by hand any implementation that only this universe finds.
- **Convention binding:** binds `IName` to `Name` when both are in the same namespace and no other type compiled in the same project implements or extends the interface (subclasses, abstract classes and derived interfaces count; ignore-convention types do not). Implementations in other projects do not block it. It adds an ordinary registration, skips services that are already registered, and the first binding emitted for an interface wins.
- **Self binding:** registers each eligible concrete class as itself, so that instance sets can resolve it. It skips types that are already registered. For the exclusions, see Diagnostics in your language reference.
- **Singleton marker and scoped marker:** set the convention lifetime. Without a marker the lifetime is transient. Put the marker on the implementation class itself.
- **Ignore-convention marker:** removes a class from convention binding and self binding. The class stays discoverable, so an instance set that includes it needs an explicit registration of the class as itself.
- **Current default universe:** returns the same universe that type discovery registers. Use it in code that runs outside a container, such as composition-time setup.
- **Ensure generated providers are registered:** loads the assembly reference closure so that every generated provider registers itself. Call it only before you build a universe yourself; type discovery, both conventions and the current default universe already call it.
- **Register a hand-written provider:** adds a provider to the generated-provider registry, so the next default universe includes it. A provider that also supplies convention and self bindings gets them registered by both conventions; it must then keep its implementations' constructors through trimming itself. Use it only when the generator cannot run for some assembly.
- **Static global universe and freshly constructed universe:** avoid both. The static universe is a snapshot taken the first time anything touches it, so it misses providers registered later. Constructing a universe yourself repeats the expensive build. Use the container's universe or the current default universe instead.
- **Derived types for a universe:** returns one shared polymorphic-type registry for each universe, held weakly. Use it when composing serializers against a specific universe, and never substitute the static global registry for a host's own universe.

Diagnose:

- **Fundamentals-only universe:** a clue, not proof, that no application project ran the generator; the application assemblies may also have been absent when the universe was built.
- **Missing-contributor check:** names project-referenced libraries that contributed nothing to a universe. It loads nothing, so it can also name libraries that have nothing to discover.
- **Discovery event source:** emits an informational *universe built* event with the mode and assemblies, and a warning when the universe reached only Fundamentals.

## When something is missing

See Diagnostics in your language reference when:

- an implementation is absent from a set
- enumeration throws
- an injected plain collection is empty
- the convention bound the wrong class or none at all
- the generator fails the build
- several hosts or serializers disagree about the universe

Arc discovers its own artifacts from this universe, so the same checks apply when Arc misses a command, query or validator. Chronicle's .NET client does not: its artifacts provider scans project-referenced assemblies, and package assemblies with configured name prefixes, independently of this universe. Check that provider and its scan boundaries for a missing Chronicle artifact (`cratis-chronicle-connect-application`).
