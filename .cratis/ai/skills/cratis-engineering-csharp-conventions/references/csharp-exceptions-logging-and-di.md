<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/csharp-exceptions-logging-and-di.md -->
# Exceptions, logging, and dependency injection

## Contents

- Exceptions
- Logging
- Dependency injection
- Service lifetimes
- Host validation
- Discovering implementations

## Exceptions

Every exception type says what went wrong in domain terms. A built-in
`InvalidOperationException` says nothing; `OrderNotFound` says everything.

- Throw only for genuinely exceptional situations, never for control flow.
- Define a custom type deriving from `Exception`; never throw a built-in type.
- Never suffix the type name with `Exception`.
- Always supply a meaningful message that includes the identifying data.
- Start the XML summary with "The exception that is thrown when".
- In an Arc host, an exception no mapper handles reaches callers as a 500 failure (message
  redacted unless exception details are exposed). To give a known exception a
  public status and error code, map it (`cratis-arc-host-application`); never
  expose its message.
- Never write an empty or silently swallowing `catch`. Handle it, log it, or let
  it propagate. When recovery is correct for a specific condition, use an
  exception filter and make the recovery observable.

```csharp
/// <summary>
/// The exception that is thrown when an order does not exist.
/// </summary>
/// <param name="orderId">The <see cref="OrderId"/> that was not found.</param>
public class OrderNotFound(OrderId orderId)
    : Exception($"Order '{orderId}' does not exist");
```

```csharp
var order = await orders.Find(orderId) ?? throw new OrderNotFound(orderId);
```

```csharp
try
{
    await notifications.Send(receipt);
}
catch (NotificationChannelUnavailable error) when (receipt.IsOptional)
{
    logger.OptionalReceiptDeferred(receipt.Id, error);
    await deferredReceipts.Enqueue(receipt);
}
```

### Model expected outcomes in the signature

Ask what the caller does. If a caller normally records an impediment, retries,
changes its response or branches on a catch, the outcome belongs in the
signature. Use `Option<T>` for ordinary absence, `Result<TResult, TError>` for a
value or a named reason, and keep exceptions for invariant or unrecoverable
faults. All live in `Cratis.Monads`.

Before: `Task<Shipment> Ship(OrderId orderId)` throws when the order cannot ship,
and every caller wraps it in `try`/`catch`.

After: `Task<Result<Shipment, ShipmentRefusal>> Ship(OrderId orderId)`, where
`ShipmentRefusal` names each outcome, such as `AlreadyShipped` or `NotPaid`.
Return the value with `Result.Success<Shipment, ShipmentRefusal>(shipment)` or
return the reason with `Result.Failed<Shipment, ShipmentRefusal>(refusal)`.
The caller branches explicitly:

```csharp
var result = await shipping.Ship(orderId);
if (result.TryGetError(out var refusal))
{
    return Refuse(refusal);
}

return Accept(result.GetResult());
```

For absence, use `Some(value)` or `None()`:

```csharp
public async Task<Option<Order>> Find(OrderId orderId)
{
    var order = await store.Find(orderId);

    return order is null ? Option<Order>.None() : Option<Order>.Some(order);
}
```

Read it with `TryGetValue`, or fold both cases with `MatchCase`:

```csharp
var label = (await orders.Find(orderId)).MatchCase(_ => _.Number.ToString(), _ => "none");
```

## Logging

- Use structured logging with named placeholders.
- Inject `ILogger<T>` where `T` is the containing class.
- Keep message definitions in a separate `<ClassName>LogMessages.cs` file as an
  `internal static partial` class named `<ClassName>LogMessages`.
- Declare each message with `[LoggerMessage(<level>, "<template>")]` and do
  **not** supply an event id.
- Choose the level deliberately: `Trace`, `Debug`, `Information`, `Warning`,
  `Error` or `Critical`.
- Attach a caught exception by adding an `Exception` parameter; it is not a
  placeholder in the template.
- Guard an argument that is expensive to compute with `logger.IsEnabled(<level>)`
  before building it.

`CRARCH0024` requires the `LogMessages` suffix for a `[LoggerMessage]` container, but `CRARCH0015` independently requires every static class to end in `Extensions`, `Converters`, `Ids`, `WellKnown`, or `Defaults`. No suffix satisfies both. When both rules apply, keep the logging convention and escalate to the repository owner for approval of a file-scoped `CRARCH0015` exception limited to the affected container, or an analyzer fix that exempts those containers. Do not suppress either rule unilaterally or claim the example passes both unchanged.

```csharp
// InvoicingLogMessages.cs
namespace Shop.Orders;

internal static partial class InvoicingLogMessages
{
    [LoggerMessage(LogLevel.Information, "Issuing invoice for order '{OrderId}'")]
    internal static partial void IssuingInvoice(this ILogger<Invoicing> logger, OrderId orderId);

    [LoggerMessage(LogLevel.Warning, "Could not issue invoice for order '{OrderId}'")]
    internal static partial void CouldNotIssueInvoice(this ILogger<Invoicing> logger, OrderId orderId, Exception exception);
}
```

```csharp
public class Invoicing(IInvoices invoices, ILogger<Invoicing> logger)
{
    public async Task Issue(OrderId orderId)
    {
        logger.IssuingInvoice(orderId);
        await invoices.Create(orderId);
    }
}
```

## Dependency injection

The framework discovers and wires dependencies by convention. Explicit
registration is the exception, not the rule.

- Prefer constructor injection. Never inject `IServiceProvider` to resolve
  ordinary dependencies; that is the service-locator anti-pattern.
- An eligible `IInvoicing` → `Invoicing` pair needs no registration when both share a
  namespace and `Invoicing` is the only implementation. Eligible concrete classes
  also resolve as themselves through a separate registration. Arc calls both
  passes; for an independent Fundamentals host, the extension methods are
  `AddBindingsByConvention()` and `AddSelfBindings()`. Both prefer registered
  generated metadata for their respective pass and fall back to reflection if
  none is available. Both also ensure the unkeyed meter and activity source
  registrations exist.
- Mark lifetime with `[Singleton]` or `[Scoped]` from `Cratis.DependencyInjection`
  rather than registering explicitly; no attribute means transient.
  `[IgnoreConvention]` takes a class out of both convention passes.
- Register explicitly when the convention cannot bind the intended service or
  when sharing identity across service keys. Interface convention does not select
  a winner among several non-ignored implementations. Self-binding excludes
  static and abstract types, interfaces, exceptions, `System` and `Microsoft`
  namespaces, and types with primitive or record parameters in a public
  constructor. Register before `AddCratisArc`, because the
  convention passes run inside it and skip a service type that already has a
  registration. To change a binding after `AddCratisArc`, `Replace` it: a later
  plain `Add...` adds a second registration that wins for single resolution but
  also appears in every `IEnumerable<T>`.
- Arc resolves the parameters of a command's `Handle()` and `Provide()` and of a
  model-bound query method from the service scope by type; it supplies a
  `CancellationToken` itself.

```csharp
// Preferred: constructor injection
public class Invoicing(IInvoices invoices);

// Avoid: service locator
public class Invoicing(IServiceProvider provider)
{
    Task Issue(OrderId orderId) =>
        provider.GetRequiredService<IInvoices>().Create(orderId);
}
```

## Service lifetimes

Lifetime is per registration: transient creates a new instance on resolution,
scoped caches one per scope, and singleton caches one per provider. The automatic
interface and self bindings use separate descriptors, so their scoped or
singleton instances can differ. Prefer using a single service key. If both keys
must share identity, explicitly register the concrete once and forward from the
interface to that registration in the composition root before adding Arc. This
example uses a non-disposable service; prefer one service key for disposable
services so there is only one registration responsible for disposal:

```csharp
builder.Services.AddScoped<Invoicing>();
builder.Services.AddScoped<IInvoicing>(services => services.GetRequiredService<Invoicing>());
```

Use matching singleton registrations only when the underlying service is safe
as a singleton. Anything that depends on a scoped service must be scoped or
transient and resolved in a scope. Remove `[Singleton]` for those collaborators;
use `[Scoped]` when they must share identity within a scope. Never cache a
tenant, principal, claims or HTTP context in a singleton; read the current
context from an accessor at the point of use.

A single-tenant deployment does not make a tenant-bound dependency process-wide.
Keep tenant-bound services scoped or transient from the start; waiting for a
second tenant means debugging captive state in production.

| Dependency | Lifetime | Symptom when captured by a singleton |
| --- | --- | --- |
| Chronicle client (`IChronicleClient`) | Singleton transport registered in the provider | Safe to share the client, not a tenant-resolved handle |
| Event store, event log and handles resolved for the current namespace | Resolve for the authorized namespace per operation | Events go to the first request's namespace |
| Tenant-routed MongoDB client, database or collection | Resolve for the authorized tenant | Reads see another tenant's data, or always empty |
| EF Core `DbContext` | Keep local to the operation using it | Stale tracked entities, concurrent-use errors |
| Read model injected into a command | Resolve for that command and key | The first command's instance is reused |

Inject a shared transport into singletons and a handle resolved for the current
scope only into scoped or transient services. See `cratis-arc-isolate-tenant` and
`cratis-arc-connect-storage` for namespace and storage setup.

### Ambient identity and caches

A singleton `IHttpContextAccessor` is fine when it is read per call; keeping a
principal, roles or correlation id in a field is not. A singleton cache filled
by the first request returns its result to the next user: scope the cache, or
key it by the authorized tenant and, where results differ per user, the user.
Keep no unkeyed static tenant or user data.

### Scoped work in a singleton host service

When an inherently singleton host service must do scoped work, inject
`IServiceScopeFactory` and create and dispose one scope per unit of work. An
empty service scope is not a tenant context; establish the tenant for work that
does not originate in a request.

```csharp
public class Reminders(IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var overdue = scope.ServiceProvider.GetRequiredService<IOverdueInvoices>();

        await overdue.Remind(stoppingToken);
    }
}
```

### Work outside a request

Work that does not originate in a request carries the authorized store and
tenant explicitly and awaits `client.GetEventStore(storeName, tenantNamespace)`
on the `IChronicleClient`. A new service scope does not carry the tenant. During
an active observer delivery, use the matching scoped context, and never cache the
resolved store in a process-wide collaborator. See
`cratis-chronicle-connect-application` for the connection.

## Host validation

Arc's default is scope validation only in Development, with build-time validation
off. The project requires scope validation in every environment: resolve and
exercise the application's paths with it on locally, fix all captive dependencies,
then keep the override in shared environments including production. Leave
build-time validation off because context-bound registrations need an active
command or request. Without scope validation, those dependencies can be captured
or resolved from the root.

Call `UseDefaultServiceProvider` after `AddCratisArc` and set both options:

```csharp
builder.AddCratisArc();
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = false;
});
```

### Proving isolation

Scope validation and startup checks do not exercise request-time factory paths,
and a constructor-only check misses transitive and convention-discovered
dependencies. Prove isolation with specifications:

- An architecture spec that reflects over `[Singleton]` types and expects no
  constructor to take a known scope-bound type (stores, collections, database
  contexts). It catches only direct mistakes.
- Integration specs that resolve and use the services with a real request or
  command context, alternating two tenants and two users, and assert that
  neither sees the other's result, even for a single-tenant deployment.

## Discovering implementations

Inject `IInstancesOf<T>` from `Cratis.Types` when the consumer needs every
convention-discovered implementation, and `IImplementationsOf<T>` when it needs
only the types:

```csharp
public interface IDiscountRule
{
    bool Applies(Order order);
}

public class LoyaltyDiscount : IDiscountRule { /* ... */ }
public class BulkDiscount : IDiscountRule { /* ... */ }

public class Discounts(IInstancesOf<IDiscountRule> rules)
{
    public IEnumerable<IDiscountRule> For(Order order) => rules.Where(_ => _.Applies(order));
}
```

Both rules are found without registration. Delete any per-implementation
`AddTransient<IDiscountRule, ...>()` calls and the `IEnumerable<IDiscountRule>`
consumer they fed. Leave transient implementations unannotated; do not mark
them `[Singleton]` to avoid registration.

The type set is fixed when `IInstancesOf<T>` is created, and each enumeration
resolves every implementation as its own concrete type from the provider that
created it. An implementation must therefore resolve as itself: one whose
constructor takes a primitive or a record needs an explicit self-registration.
Resolve the consumer inside a scope when an implementation is scope-bound; a
singleton consumer resolves from the root and cannot use request-bound
implementations safely. Use `IEnumerable<T>` when the service contract calls for
the container's explicitly registered collection, not for convention discovery.
