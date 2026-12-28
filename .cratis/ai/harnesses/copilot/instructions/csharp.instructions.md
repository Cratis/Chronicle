---
applyTo: "**/*.cs"
paths:
  - "**/*.cs"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/csharp.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# C# conventions

Follow the repository's `.editorconfig`, analyzers, SDK and language version. `cratis-engineering-csharp-conventions` teaches style, naming, XML docs, logging, outcomes and service lifetimes.

- Fix `CRARCH` diagnostics instead of suppressing them; look each up by ID. `CRARCH0012` (async void) and `CRARCH0014` (test types in production) are errors. Run `dotnet format` only when the repository gate requires it.
- Use records for immutable data and primary constructors for injected dependencies. Derive concepts from `ConceptAs<T>` and only an event-history identity from `EventSourceId<T>`.
- When callers normally branch on an outcome, return it in the signature instead of throwing. Use `Cratis.Monads` by default: `Option<T>` for a value or ordinary absence (create absence with `Option<T>.None()`, never null), and `Result<TResult, TError>` when the caller must learn why it failed (`Result<TError>` when there is no success value). Use an abstract record with sealed case records only for several named domain outcomes these types cannot express, and switch on it exhaustively: one arm per case plus a default arm that fails loudly. Read an option or result with `TryGetValue`/`TryGetResult` or `MatchCase`. Call `GetValue()`/`GetResult()` or an explicit extraction cast only where the other case is impossible, because they throw on it; never use `AsT0`.
- Compose through constructor-injected collaborators. Inherit only from a documented framework extension point, because inheriting a concrete class couples you to its internals. Keep existing concept and result or envelope shapes when modernizing: they are public contracts.
- Put filters and existence checks in the query (`Where`, `Any`) and keep `foreach` for effects. Expose immutable collections.
- A singleton must not capture a tenant-, user-, request- or scope-bound service, directly, transitively or through convention discovery: it serves one tenant's state to the next. Drop the singleton lifetime first; if the host forces one, open a scope per unit of work and set the tenant before resolving.
- Never keep tenant or user data copied out of a scoped service (claims, roles, resolved stores) in a singleton or static field. Read the current user per call and include the tenant, and the user where relevant, in cache keys. Off-request, carry the store and tenant explicitly and `await client.GetEventStore(storeName, tenantNamespace)` rather than opening a scope, which carries no tenant; in an observer delivery use its scoped context.
- Keep scope validation on and fix every offender. Leave `ValidateOnBuild` off: Arc supplies context-bound registrations that cannot be built up front. Cover consequential lifetime and cross-tenant failures with specs.
- Discover every implementation of a contract with `IInstancesOf<T>` (`IImplementationsOf<T>` for types only), never `IEnumerable<T>` or a hand-kept list, and resolve its consumer in the scope the implementations need. Mark a non-transient implementation `[Singleton]` or `[Scoped]` (`cratis-fundamentals-type-discovery`).
- Declare metrics and spans as generated methods on `IMeter<T>` and `IActivitySource<T>` and dispose every span scope. Never put credentials, personal data or unbounded identifiers in tags (`cratis-fundamentals-telemetry`).
- In application code keep projections free of effects. Return provider work that must succeed before commit as a command operation (`cratis-arc-declare-operation`) and put irreversible effects in a reactor, because a call made inside the handler is not reversed when the commit fails. A reactor reads keyed state through `IReadModels` and never reads or appends to the event log directly.
- Rules load by file pattern: apply `efcore`, `reactors`, `orleans` and `specs.csharp` by subject even when the file name does not match.
