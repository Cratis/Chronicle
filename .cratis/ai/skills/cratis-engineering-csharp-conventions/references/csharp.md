<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/csharp.md -->
# C# conventions and worked patterns

Read the project's `.editorconfig`, analyzers, SDK, `LangVersion`, and `TargetFramework` or `TargetFrameworks` first. Follow the project's header, import and brace rules. Cratis framework repositories set the header in `.editorconfig` (`file_header_template`); start new handwritten C# files there with these two lines, before any `using`:

```csharp
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
```

An application repository uses its own header, or none.

Most Cratis framework projects enforce Release warnings as errors; do not assume a Debug pass is the release gate. One type per matching file is the framework house rule, not universal StyleCop enforcement: check whether SA1402 and SA1649 are enabled. In application slices, group the backend artifacts by behavior instead.

## Style and organization

- [Code style](csharp-code-style.md): records, primary constructors, nullability, async, collections, nested loops, target compatibility, XML documentation, and changing existing code.
- [Domain philosophy](csharp-domain-philosophy.md): name and compose a feature by domain and behavior rather than by technical role.

Use PascalCase for types and members, camelCase for locals and parameters, `_camelCase` for explicit private fields, and the `I` prefix for interfaces. Avoid class suffixes `Async`, `Impl`, `Manager`, `Helper` and `Service`; in feature code also avoid technical role names such as `Controller`, `Handler`, `Factory`, `Base` and `ViewModel`. Use abbreviations only when widely understood, such as `Id`, `Xml`, `Json` and `Url`. Omit the explicit `private` modifier except `private set` or `private init` on a public property.

## Outcomes and faults

- [Monads](csharp-monads.md): released outcomes, factory overloads, case readers and conversions.
- [Exceptions and expected outcomes](csharp-exceptions-logging-and-di.md#exceptions): decide what belongs in the signature and when to throw or handle a custom exception.

`CRARCH0002` checks these built-ins: `Exception`, `InvalidOperationException`, `ArgumentException`, `ArgumentNullException`, `ArgumentOutOfRangeException`, `NotImplementedException`, `NotSupportedException`, `ApplicationException` and `NullReferenceException`. The house rule is broader: use a custom type for explicitly thrown domain or invariant faults, regardless of what the checker catches.

## Logging

See [Logging](csharp-exceptions-logging-and-di.md#logging) for generated messages, typed categories, guarding expensive arguments and escalating the `CRARCH0015` / `CRARCH0024` conflict.

```csharp
using Microsoft.Extensions.Logging;

namespace Processing;

internal static partial class BatchLogMessages
{
    [LoggerMessage(LogLevel.Information, "Completed {Count} items")]
    internal static partial void Completed(this ILogger logger, int count);
}
```

**Common mistakes:** Do not interpolate a message template, include the exception as a placeholder, or compute an expensive argument before checking `IsEnabled`.

## Dependency injection

See [Dependency injection](csharp-exceptions-logging-and-di.md#dependency-injection) for convention and explicit bindings, [Service lifetimes](csharp-exceptions-logging-and-di.md#service-lifetimes) for forwarding, and [Host validation](csharp-exceptions-logging-and-di.md#host-validation) for the Arc override and checks that prove isolation.

Prefer abstractions in constructors. `CRARCH0018` exempts abstract classes, `*Options` and `*Settings`, Arc read models, special types (such as strings) and sealed System types; it does not require wrapping these legitimate inputs in interfaces.

## Fundamentals helpers

See [Fundamentals helpers](csharp-fundamentals-helpers.md) before writing a small utility (exception messages, casing, correlation, async gates, live-result reshaping, reflection, JSON nodes): it says which shipped helper to use and which ones are for infrastructure only.

## Alternate implementations

See [Alternate implementations and stubs](csharp-alternate-implementations.md) to preserve the real filter contract across storage engines and prove parity with a shared spec.
