<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/exceptions-logging-and-di.md -->
# Exceptions, logging, and dependency injection

## Contents

- Exceptions
- Logging
- Dependency injection
- Service lifetimes — anything taking a scoped dependency is scoped or transient
- Discovering implementations

## Exceptions

Every exception type communicates *what went wrong in domain terms*. A built-in
`InvalidOperationException` says nothing; a domain `AuthorAlreadyRegistered`
says everything.

- Throw only for genuinely exceptional situations, never for control flow.
- Always define a custom type deriving from `Exception`. Never throw a built-in
  exception type.
- Never suffix the type name with `Exception`.
- Always supply a meaningful message.
- Document the type with an XML summary starting "The exception that is thrown
  when …".
- Never write an empty or silently swallowing `catch`. Handle it, log it, or let
  it propagate. When ignoring is genuinely correct, use an exception filter
  (`catch (<ExceptionType>) when (<condition>)`) whose body states the decision
  through a comment or a fallback — never a bare `catch { }`.

```csharp
/// <summary>
/// The exception that is thrown when <condition>.
/// </summary>
/// <param name="<parameterName>">The <see cref="<ParameterType>"/> that <description>.</param>
public class <DomainExceptionName>(<ParameterType> <parameterName>)
    : Exception($"<message> '{<parameterName>}' <detail>");
```

```csharp
var <identifier> = await <source>.<FindMethod>(<argument>)
    ?? throw new <DomainExceptionName>(<argument>);
```

## Logging

- Use structured logging with named parameters.
- Inject `ILogger<T>` where `T` is the containing class.
- Keep message definitions in a separate `<ClassName>Logging.cs` file as a
  `static partial` internal class.
- Use the `[LoggerMessage]` attribute and do **not** supply an `eventId`.
- Choose the level deliberately: `Information`, `Warning`, `Error`, `Debug`.

```csharp
// <ClassName>Logging.cs
namespace <RootNamespace>.<Feature>;

static partial class <ClassName>Logging
{
    [LoggerMessage(LogLevel.Information, "<message> '{<Parameter>}'")]
    internal static partial void <MessageName>(
        this ILogger<<ClassName>> logger, <ParameterType> <parameter>);
}
```

```csharp
public class <ClassName>(ILogger<<ClassName>> logger)
{
    public Task <MethodName>(<ParameterType> <parameter>)
    {
        logger.<MessageName>(<parameter>);
        <statement>;
    }
}
```

## Dependency injection

The framework discovers and wires dependencies by convention. Explicit
registration is the exception, not the rule.

- Prefer constructor injection. Never inject `IServiceProvider` to resolve
  ordinary constructor dependencies — that is the service-locator anti-pattern.
- Mark a singleton with the `[Singleton]` attribute rather than registering it
  explicitly.
- A convention-based `IFoo → Foo` pair needs no registration. The convention
  binds only when `IFoo` and `Foo` share a namespace and `Foo` is the single
  implementation, and it skips any service type already registered. An
  interface in a contracts project with its implementation elsewhere is not
  covered: register it explicitly, and apply any generated bindings after the
  explicit registrations so they only fill gaps.
- Command and query `Handle()` parameters resolve from DI by type.

```csharp
// Preferred — constructor injection
public class <ClassName>(<ICollaboratorType> <collaborator>);

// Avoid — service locator
public class <ClassName>(IServiceProvider provider)
{
    void <MethodName>() =>
        provider.GetService<<ICollaboratorType>>()!.<Method>();
}
```

## Service lifetimes — anything taking a scoped dependency is scoped or transient

For a convention-bound service, remove `[Singleton]` when it depends on a scoped
service. Use `[Scoped]` only when collaborators must share its instance in one
scope. Never cache a tenant, principal, claims, or HTTP context in a singleton.
Reading the current context from an accessor at the point of use is different
from holding a context value across requests.

Scope validation rejects captive dependencies. Without it, request-specific
reads can resolve against the root scope and return empty or incorrect data.
Validate the service graph in the host; use specifications to prove isolation
with different scopes and tenants. A constructor-only check is not a substitute
for a behavior specification or for transitive lifetime validation.

Choose an explicit scope when an inherently singleton host service must do
scoped work. Create and dispose one scope per unit of work, and establish the
tenant for work that does not originate in a request. An empty service scope
is not a tenant context.

```csharp
public class Worker(IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var work = scope.ServiceProvider.GetRequiredService<IBackgroundWork>();

        await work.Run(stoppingToken);
    }
}
```

Keep Arc's default host settings: `ValidateOnBuild` is off because some
registrations require an active command or request; `ValidateScopes` remains
on in Development. When configuring the provider explicitly, preserve those
settings for Arc. Neither startup nor scope validation alone exercises the
request-time factory paths; resolve and use those services in integration
specifications with the relevant request or command context.

## Discovering implementations

Inject `IInstancesOf<T>` from `Cratis.Types` when the consumer needs the
convention-discovered implementations. No lifetime annotation is needed for
transient implementations or a transient consumer:

```csharp
public class Rules(IInstancesOf<IRule> rules)
{
    // Enumerate rules in the consumer's scope.
}
```

The type set is fixed at construction, and each enumeration resolves instances
through the captured provider. Resolve a scoped or transient consumer inside a
scope when an implementation is scope-bound. A singleton cannot use this to
access request-bound implementations safely. Use `IEnumerable<T>` when the
service contract calls for the container's explicitly registered collection,
not for convention discovery. `IEnumerable<T>` is also a normal return type.
