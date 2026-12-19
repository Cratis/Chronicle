---
name: cratis-engineering-csharp-conventions
description: Use when writing or reviewing C# in Cratis for naming, style, expected outcomes and the Cratis.Monads outcome types (`Result`, `Option`, `Catch`), logging, dependency lifetimes or architecture diagnostics. Not for writing specifications (use cratis-specifications-exercise-backend).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/SKILL.md -->

# Cratis C# engineering conventions

## Contents

- Default path
- Capability catalog

Use the conventions to make changes discoverable by domain, failures visible in contracts, and dependencies safe at runtime. The analyzer and dependency wiring described here are C#-only. Enforce the project's own configuration; a house rule can apply even when an analyzer cannot detect a violation.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Example names are illustrative.

## Default path

1. Read the project's style, analyzer and target settings. Place work in the plural-named domain feature, not a technical layer or a feature wrapper; confirm the namespace follows its folder and names use the domain's vocabulary.
2. Use immutable data and compose behavior through constructor-injected abstractions. Keep public collections immutable and task failures observable; await each task or return it to the caller.
3. Let the host bind a unique conventional implementation as transient. Choose a longer lifetime only when the consumer needs shared identity and the full dependency graph permits it. Fix scope violations locally, then require scope validation in all environments, without eager build-time service validation. See Host validation in your language reference.
4. Put expected outcomes in the signature; throw a named domain exception for an invariant breach or unrecoverable fault. Log through generated structured messages on the consuming type's logger. If both logging-container and static-class naming diagnostics apply, use the escalation in Logging; no compliant name satisfies both.
5. Document the public contract and verify a warning-free Release build for every declared target and passing affected specifications. Stop and report if applying a convention would break a published contract, such as renaming a public type or changing an event or concept shape.

In C#, read `references/csharp-fundamentals-helpers.md` when about to write a small utility (exception messages, casing, correlation, async gates, reflection, JSON nodes) or when unsure whether a `Cratis.Fundamentals` helper belongs in application code.

Use `cratis-platform-deliver-slice` for end-to-end slice placement, `cratis-fundamentals-concept` for typed domain values, `cratis-fundamentals-type-discovery` for discovered sets, `cratis-fundamentals-telemetry` for generated metrics and spans, or `cratis-observability` for service-wide observability.

## Capability catalog

### Structure and style

- **File layout:** Start every file with the repository license header if the repository uses one; never add a header to a repository that has none. Use a file-scoped namespace, sorted single-line imports (system first), no unused imports, and the shortest unambiguous qualification for collisions.
- **Cohesion:** In framework code keep one type per matching file as a house rule; in application slices group backend artifacts by behavior. StyleCop enforcement varies by project.
- **Names:** Use American English, plural names consistently across features, routes and schemas, customary casing and interface prefix, and no generic technical postfix. Order public members first and private nested types last.
- **Records and copies:** Model data as records; produce changed copies and use immutable members where sharing would otherwise leak state.
- **Primary constructors:** Use for injected collaborators; keep explicit fields for state that needs separate initialization or ownership.
- **Local declaration and member bodies:** Infer local types when possible; use expression bodies for simple members, a separate final return for blocks, and braces on multiline bodies. Omit empty type bodies when allowed.
- **Matching and text:** Prefer patterns and switch expressions over branch chains, interpolation over format calls or concatenation, and compiler-checked member names over literals.
- **Collections:** Use collection expressions on supported toolchains, supplying a capacity or comparer only when needed. An interface alone does not protect a mutable backing object: expose an immutable snapshot or safe wrapper.
- **Iteration:** Select and test existence in the query; loop for effects. Use labeled exits or continues to target an outer loop when the project compiler supports them; otherwise prefer extracting the operation over flags or jumps.
- **Nullability:** Use null patterns, trust non-nullable annotations, and suppress a warning only after proving the invariant.
- **Concurrency:** Use a dedicated lock object supported by all project targets; use asynchronous task results, never synchronous waits or detached calls. Void-returning asynchronous methods are for event handlers that require them.
- **Compatibility:** Check syntax and runtime dependencies separately; use a common API where possible or guard target-specific code and provide a fallback for the other targets.
- **XML documentation:** Cover public types, members and operators with multiline summaries, parameters, non-void returns and thrown types. Inherit existing documentation and use checked cross-references.

### Outcomes and faults

See Monads in your language reference for the exact factories, conversions, and case readers.

- **Plain result:** Signal success or failure with no payload; create either case and inspect the success flag.
- **Result with typed error:** Create empty success or failure carrying a reason; use when callers need to distinguish refusals but no value is returned.
- **Result with value and typed error:** Create success carrying a value or failure carrying a reason; use for two normal caller-visible branches.
- **Option:** Create present or absent explicitly; inspect presence when a missing value is ordinary and needs no explanation.
- **Catch without value:** At a throwing boundary, record completed work or a captured exception.
- **Catch with value:** At a throwing boundary, record the returned value or a captured exception.
- **Catch with value and typed error:** At a throwing boundary that also reports a normal refusal, distinguish success, refusal, and exception.
- **Factory shortcuts:** Use the generic success and failure overloads on the plain Result or Catch type for the corresponding typed case; the fault factory names the exception case of Catch explicitly.
- **Conversions:** Use a payload conversion only if its case is clear; use named factories for ambiguous payload types and prefer case readers to casts.
- **Read a value, result, typed error, or exception:** Try the corresponding case reader when branching; use the requiring reader only when the case is known because it throws otherwise.
- **Match:** Map each case to a common result when transforming the outcome.
- **Switch:** Run the action for the active case when no value needs to be returned.
- **Rethrow:** Propagate only the captured exception when handling a Catch would hide an unexpected failure; a typed refusal is not rethrown.
- **Custom exception:** Use a domain-named type without the exception suffix, meaningful data and a documented message contract, rather than throwing a general built-in exception.
- **Filtered catch:** Limit recovery to the expected failure condition and produce an observable fallback; never swallow silently. For several distinct domain outcomes, use a closed set of domain cases rather than exceptions.

### Logging and injection

- **Generated message:** Give each message a level and named structured fields; attach caught exceptions separately and omit explicit event identifiers.
- **Message container:** Keep generated messages as extensions in a separate internal, static, partial logging container. Escalate conflicting analyzer rules rather than renaming or suppressing ad hoc.
- **Typed logger:** Use the containing type as category; guard expensive argument computation with the level check.
- **Traces and metrics:** Use generated telemetry rather than creating spans and instruments directly.
- **Constructor injection:** Prefer interfaces and cohesive collaborators over a long constructor or a service locator. A singleton host job that needs scoped work explicitly opens and disposes a scope per unit and establishes the authorized tenant context separately.
- **Interface convention pass:** Bind the uniquely implemented interface to its same-namespace, matching-name class; call this pass directly only in a host without Arc.
- **Self-binding pass:** Bind eligible concrete classes as themselves; call directly only without Arc. Ineligible constructors or types need explicit registration if requested.
- **Transient:** Leave the class unannotated for separate instances on resolution.
- **Scoped:** Share one instance per registration in each scope; use for scope-bound work and identity shared within a request or command.
- **Singleton:** Share one instance per registration in the provider; use only when thread-safe and free of tenant, user, request and other scoped state, including transitively captured dependencies.
- **Opt out of convention:** Exclude a class from both passes when registration must be explicit.
- **Override a binding:** Register before Arc's convention passes, or replace afterwards rather than adding a second registration.
- **Forward a binding:** Use only when interface and concrete resolutions must share identity; the two convention descriptors do not share the cached instance.
- **Host scope validation:** Require scope validation in all environments; Arc enables it only in Development unless overridden. Keep eager build-time validation off for context-bound services.
- **Discover instances:** Inject the discovered instance set and resolve it in a scope that fits the implementations.
- **Discover types:** Inject the discovered type set when no resolution is needed.
- **Explicit registration set:** Inject the container's ordinary collection only when the contract calls for explicitly registered contributions.
- **Method injection:** Use Arc's registered parameter resolution at supported command and model-bound query entry points; see Dependency injection.

### Architecture diagnostics

These triggers describe the optional Architecture analyzer, not every house rule. Only CRARCH0012 and CRARCH0014 default to errors; those two and CRARCH0019 skip specification and test folders. Release treats enabled warnings as errors when the project configures that gate.

| Diagnostic | Trigger and action |
| --- | --- |
| CRARCH0001 | Direct subclass of the base exception type with the exception suffix; use the failure name. |
| CRARCH0002 | Thrown expression whose type is on the built-in blocklist; use a custom exception. |
| CRARCH0003 | Class with a forbidden technical suffix; use domain naming. |
| CRARCH0004 | Namespace containing an interior Features segment or ending in that segment; remove the wrapper. |
| CRARCH0005 | Region directive; split by responsibility. |
| CRARCH0006 | Direct logging call recognized by name and logging type or namespace; generate a message. |
| CRARCH0007 | Service-provider parameter in a class constructor; inject the collaborator. |
| CRARCH0008 | Equality or inequality comparison with a null literal; use a null pattern. |
| CRARCH0009 | String formatting call or string addition; interpolate. |
| CRARCH0010 | More than seven class constructor parameters; reassess cohesion. |
| CRARCH0011 | More than 400 effective lines after skipping blank lines and lines that begin or continue a comment; split distinct responsibilities. |
| CRARCH0012 | Asynchronous void method without the recognized sender and event-arguments parameter pair; return a task. |
| CRARCH0013 | Parameterless Wait call, Task.Result access, or chained GetAwaiter and TaskAwaiter.GetResult calls; await instead. |
| CRARCH0014 | Production reference to a type in a recognized testing namespace; keep tests out of production. |
| CRARCH0015 | Static class name lacks an approved suffix; see Logging for the rule conflict. |
| CRARCH0016 | Interface starting with the interface prefix has no concrete implementing class in the compilation; check the contract. |
| CRARCH0017 | Class namespace does not end in its logical subfolder suffix under the Source directory; align folders and namespaces even when not checked. |
| CRARCH0018 | Concrete class constructor injection outside the analyzer's exceptions; inject an abstraction. |
| CRARCH0019 | Method with the asynchronous suffix but no synchronous counterpart on the same type; omit the suffix. |
| CRARCH0020 | Bare invocation statement returning Task or ValueTask, with continuation exceptions; await or return. This is not task-flow analysis. |
| CRARCH0021 | Serializable attribute on a named type; remove it. |
| CRARCH0022 | Explicit private modifier outside the allowed public-property setter or initializer; rely on default accessibility. |
| CRARCH0023 | Constructor takes an untyped logger or a different logger category; use the containing type. |
| CRARCH0024 | Message-attributed method's container is not internal, static, partial and correctly suffixed; see Logging. |
| CRARCH0025 | Direct activity-source start call; use generated spans. |
| CRARCH0026 | Direct meter creation method for an instrument; use generated metrics. |

### Alternate implementations

- **Parity:** When sharing a contract across backends, compare what narrows, how results are ordered and paged, and what missing data returns. Match the predicates for that specific entry point, not the name or type of the input.
- **Stubs:** Implement the behavior or fail loudly with a named fault; a completed task or empty collection can hide missing work.
- **Verification:** Exercise the public entry point with a shared specification across implementations, including omitted and explicit criteria. Prove lifetime and tenant isolation through request-time resolution and real use, not through a startup check alone.
