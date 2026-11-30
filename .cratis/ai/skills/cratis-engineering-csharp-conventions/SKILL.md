---
name: cratis-engineering-csharp-conventions
description: Use when writing or reviewing C# naming, formatting or service lifetimes. Not for specification authoring (use cratis-specifications-exercise-backend).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/SKILL.md -->

# Cratis C# engineering conventions

These are the house conventions Cratis maintainers apply across every
repository. They are **conventions**, not framework contracts: nothing here is
enforced by an analyzer unless this skill says so. Follow them for consistency;
do not claim the framework requires them.

## Quick reference

- Use current C# language features — records, primary constructors, pattern
  matching, collection expressions.
- `var` over an explicit type; the right-hand side already names the type.
- File-scoped namespace declarations.
- `using` directives alphabetically sorted, single-line, unused ones removed.
- No regions. A file that needs them needs refactoring instead.
- No technical postfixes on type names: no `Impl`, `Service`, `Manager`,
  `Handler`, `Base`, `Async`.
- No `Exception` suffix on exception types — `AuthorNotFound`, not
  `AuthorNotFoundException`.
- Never throw a built-in exception type. Always define a domain exception.
- `record` for events, commands, read models, concepts, and DTOs.
- `is null` and `is not null` — never `== null` or `!= null`.
- Braces go on their own lines. Leave a blank line before a standalone nested block, not between a declaration or control statement and its opening brace.
- A final `return` sits on its own line.
- Private fields are `_camelCase`; interfaces take the `I` prefix.
- American English everywhere — initialize, behavior, color, serialize.
- Every file starts with the repository license header.

## Naming

| Artifact | Convention | Example |
| --- | --- | --- |
| Type, method, public member | PascalCase | `RegisterAuthor`, `AuthorId` |
| Private field | `_camelCase` | `_eventLog` |
| Local variable | camelCase | `authorId` |
| Interface | `I` prefix | `IEventLog` |
| Exception type | No `Exception` suffix | `AuthorNotFound` |
| Feature folder | Pluralized domain noun | `Authors/` |
| Concept file | The concept name | `AuthorId.cs` |

Avoid abbreviations unless they are universally known (`Id`, `Xml`, `Json`,
`Url`). Never add a prefix or postfix that names a technical role —
`Controller`, `ViewModel`, `Handler`, `Manager`, `Factory`, `Base`. Name after
the domain, not the pattern.

## Where the detail lives

| Topic | Reference |
| --- | --- |
| Records, primary constructors, `var`, collections, nullable, async, pattern matching, XML documentation | [code-style.md](references/code-style.md) |
| Custom exceptions, structured logging, dependency injection, service lifetimes, implementation discovery | [exceptions-logging-and-di.md](references/exceptions-logging-and-di.md) |
| CUPID, cohesion over layers, ubiquitous language, immutability | [domain-philosophy.md](references/domain-philosophy.md) |

Read the reference that covers the decision at hand rather than all three.

## Dependency lifetimes

Use constructor injection. For services discovered by Cratis conventions, leave
transient services unannotated. Use `[Scoped]` when they need one instance per
scope, and `[Singleton]` only for process-wide, thread-safe services whose entire
dependency graph is safe at that lifetime. A captive dependency can fail scope
validation; without it, the singleton can retain root-scope state instead of the
request's state.

Inject `IInstancesOf<T>` for convention-discovered implementations. Use
`IEnumerable<T>` when consuming the container's explicitly registered service set
(for example a third-party registration contract); it is not type discovery.

## Verify

- Every file carries the repository license header and a file-scoped namespace.
- `using` directives are sorted, single-line, and free of unused entries.
- No regions, no technical postfixes, no `Exception` suffix.
- Every thrown exception is a domain type deriving from `Exception` with a
  meaningful message and an XML `<exception>` or `<summary>` doc starting with
  "The exception that is thrown when".
- No `catch` block is empty or silently swallowing.
- Null checks use `is null` / `is not null`, and no defensive check contradicts a
  non-nullable annotation.
- Every public type, method, property, and operator carries multiline XML
  documentation with `<param>` and `<returns>` where applicable.
- No `[Singleton]` takes a scoped dependency or holds tenant-, user-, or
  request-bound state. Arc keeps `ValidateOnBuild` off and `ValidateScopes` on
  in Development; integration specs exercise request-time resolutions.
- No `services.Add*<TInterface, TImplementation>()` registers a type that exists
  to be discovered by convention.
- Text is American English.
- The solution builds with zero warnings and zero errors, and the affected
  specifications pass.
