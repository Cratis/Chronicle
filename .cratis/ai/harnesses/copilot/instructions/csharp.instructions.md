---
applyTo: "**/*.cs"
paths:
  - "**/*.cs"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/csharp.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# C# conventions

Apply the repository's `.editorconfig` and analyzers. Use **cratis-engineering-csharp-conventions** for style, naming, XML docs, logging, outcomes and DI. Treat `CRARCH` diagnostics as conventions to satisfy, not suppress. Use the SDK and language version configured by the repository.

- Use records for immutable domain data and primary constructors for straightforward dependency injection. Prefer named result or option types for outcomes the caller must handle; do not drive expected decisions through exceptions.
- A singleton cannot capture tenant-, user-, request- or scope-bound services, including transitive and convention-discovered dependencies. Remove the singleton lifetime first. If the host forces one, open a scope per unit of work and establish the correct tenant before resolving scoped services.
- Do not conflate scope validation with eager build validation. Keep scope validation on as a project policy; Arc’s host builder only enables it in Development by default. Arc disables `ValidateOnBuild` for context-bound registrations; do not turn it on indiscriminately. Cover consequential lifetime and cross-tenant failures.
- Use `IInstancesOf<T>` for convention-discovered implementations, not for arbitrary collections or explicitly registered pipelines. It captures the discovered types when constructed and resolves implementations when enumerated; the consumer must be resolved in a suitable scope.
- Where installed, consult `efcore` for Arc EF storage, `reactors` for after-commit effects, `orleans` for grains and `specs.csharp` for the spec runner.
