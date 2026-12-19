<!-- cratis-ai-managed: skills/cratis-engineering-csharp-conventions/references/csharp-code-style.md -->
# C# code style

## Contents

- Records
- Primary constructors
- `var`
- Expression-bodied members
- Collections
- Loops and target compatibility
- Nullable reference types
- Async
- Immutability
- Pattern matching
- String interpolation
- Interface bodies
- XML documentation
- Composition over inheritance
- Changing existing code
- Formatting and imports

## Records

Use a `record` for data: events, commands, read models, concepts and DTOs.
Records give value equality and non-destructive copies, and can still declare
methods when the data needs behavior.

```csharp
public record OrderLine(ProductId Product, Quantity Quantity);
```

## Primary constructors

Use primary constructors for all types. They remove the field-plus-constructor
ceremony.

```csharp
public class Invoicing(IInvoices invoices)
{
    public Task Issue(OrderId orderId) => invoices.Create(orderId);
}
```

Declare a field only when the type needs state or initialization beyond its
constructor parameters. Name it `_camelCase` and leave out `private`. Use `System.Threading.Lock` for a new lock when all project targets support it:

```csharp
public class Sequence
{
    readonly Lock _lock = new();
    int _current;

    public int Next()
    {
        lock (_lock)
        {
            return ++_current;
        }
    }
}
```

## `var`

Use `var` for every local whose type the compiler can infer.

```csharp
var order = await orders.Get(orderId);
var openLines = order.Lines.Where(_ => _.IsOpen).ToList();
```

## Expression-bodied members

Use the expression-bodied form for simple members.

```csharp
public string DisplayName => $"{FirstName} {LastName}";
public Task Cancel(OrderId orderId) => orders.Cancel(orderId);
```

A block-bodied member separates the work from its final `return` with a blank
line:

```csharp
public Receipt Print(Order order)
{
    var lines = order.Lines.Select(_ => $"{_.Product}: {_.Quantity}");

    return new Receipt(string.Join(Environment.NewLine, lines));
}
```

A body that spans several lines always has braces. Brace placement otherwise
follows the repository's `.editorconfig` and the adjacent code.

## Collections

Expose immutable state. Returning a list as `IEnumerable<T>` or a dictionary as `IReadOnlyDictionary<TKey, TValue>` still allows a cast back to the mutable backing type. If the feature needs a mutable working collection, expose an immutable snapshot; its elements must also be immutable if callers must not mutate them.

```csharp
public ImmutableArray<OrderLine> Lines => _lines.ToImmutableArray();
```

Prefer collection expressions when supported; supply capacity or comparer with `with(...)` only when needed and supported by the project compiler. Give the expression a target type:

```csharp
List<OrderLine> lines = [];
HashSet<string> codes = [with(StringComparer.OrdinalIgnoreCase)];
```

## Loops and target compatibility

Use LINQ for selection and `foreach` for effects. Prefer labeled `break` or `continue` over flags or `goto` to target an outer loop when the configured compiler supports labeled loop control (IDE0410 is a suggestion where configured). Otherwise extract the inner operation or use a guard and early return.

Use the repository's configured language version and SDK. For multi-targeted code, verify that new syntax, its lowering, and every API it touches work for each declared target. If an API is not common to all targets, prefer a shared equivalent; otherwise guard the newer path with the matching framework symbol and supply a fallback for the other targets. Verify every target through the project's gate. Do not enable preview syntax or change public API shape just to adopt a style feature.

## Nullable reference types

Trust the annotations; they are the first defense against null bugs.

```csharp
// Throw a domain exception for a missing value
var order = await orders.Find(orderId) ?? throw new OrderNotFound(orderId);

// Check with is null / is not null, never == or !=
if (order.Discount is not null)
{
    total = order.Discount.Apply(total);
}

// A successful lookup establishes the configured route; fail explicitly otherwise.
var route = routes.TryGetValue(order.Destination, out var configuredRoute)
    ? configuredRoute
    : throw new DeliveryRouteNotConfigured(order.Destination);
```

Do not add a null check for a parameter the annotation declares non-nullable. Use `!` only when a proven invariant is not visible to the compiler; prefer expressing that invariant through the control flow, as in the lookup above.

## Async

Return `Task` or `Task<T>`, and await or return every task-returning call.
Never block with `.Result`, `.Wait()` or `.GetAwaiter().GetResult()`. Add the
`Async` suffix only when a synchronous method of the same name exists in the
same type.

```csharp
public Task Ship(OrderId orderId) => shipments.Start(orderId);

public async Task Close(OrderId orderId)
{
    await shipments.Start(orderId);
    await invoices.Create(orderId);
}
```

A task-returning call written as a bare statement (`shipments.Start(orderId);`)
is fire-and-forget: its failure is lost.

## Immutability

Produce a changed copy with `with` rather than mutating in place.

```csharp
var shipped = order with { Status = OrderStatus.Shipped };
```

The owner of state is responsible for its mutations. Do not return a mutable
object a caller could change behind the owner's back.

## Pattern matching

Use pattern matching and switch expressions wherever they read better than a
branch chain. An arm the switch does not expect fails loudly rather than
returning a quiet default.

```csharp
if (outcome is Rejected rejected)
{
    return rejected.Reason;
}

var fee = method switch
{
    ShippingMethod.Express => 15m,
    ShippingMethod.Standard => 5m,
    _ => throw new UnknownShippingMethod(method)
};
```

## String interpolation

```csharp
// Preferred
var message = $"Order '{orderId}' is already shipped";

// Avoid
var formatted = string.Format("Order '{0}' is already shipped", orderId);
var concatenated = "Order '" + orderId + "' is already shipped";
```

Use `nameof(Order.Status)` rather than the literal `"Status"`.

## Interface bodies

End a type without members with `;`.

```csharp
// Preferred
public interface IOrderPolicy;

// Avoid
public interface IOrderPolicy { }
```

## XML documentation

Every public type, method, property and operator carries documentation.

- `<summary>` is always multiline, with its tags on their own lines.
- `<param>` for each parameter, `<returns>` for a non-void member, and
  `<exception>` for each type the member throws.
- A member that implements an interface member or overrides a documented base
  uses `<inheritdoc/>` instead of repeating the text.
- Cross-reference with `<see cref="..."/>` and `<paramref name="..."/>`.
- Say what the name does not; keep it short.

```csharp
/// <summary>
/// Defines a system that issues invoices for placed orders.
/// </summary>
public interface IInvoicing
{
    /// <summary>
    /// Issues the invoice for an order.
    /// </summary>
    /// <param name="orderId">The <see cref="OrderId"/> of the order to invoice.</param>
    /// <returns>An awaitable <see cref="Task"/>.</returns>
    /// <exception cref="OrderNotFound">The order does not exist.</exception>
    Task Issue(OrderId orderId);
}

/// <summary>
/// Represents an implementation of <see cref="IInvoicing"/>.
/// </summary>
/// <param name="invoices">The <see cref="IInvoices"/> that stores issued invoices.</param>
public class Invoicing(IInvoices invoices) : IInvoicing
{
    /// <inheritdoc/>
    public Task Issue(OrderId orderId) => invoices.Create(orderId);
}
```

## Composition over inheritance

Reuse behavior by injecting a collaborator, not by subclassing for reuse.

```csharp
public interface IExportStrategy
{
    Task Export(Report report);
}

public class ReportExporter(IExportStrategy strategy)
{
    public Task Export(Report report) => strategy.Export(report);
}
```

Do not write `ReportExporter : BaseExporter` just to share code. Inherit only
from a base type the framework documents as an extension point, such as a
specification base or an event type migration, because inheriting a concrete
class couples you to its internals.

When a method has more outcomes than a value and an error, return an abstract
result record with sealed case records and write a `switch` with one arm per
case. A hierarchy that others can extend is open, so the compiler does not prove
the switch exhaustive; keep a default arm that fails loudly.

## Changing existing code

- Preserve published concept and event shapes; they are contracts.
- Favor initializers over assignment after construction.
- Do not expose a mutable backing collection.
- Move selection into the query: `if (...) continue;` becomes `Where`, and an
  early `return true` becomes `Any`. Keep `foreach` for effects.

## Formatting and imports

- Honor `.editorconfig`. Run `dotnet format` only if the repository's gate
  requires it.
- One `using` per directive, outside the namespace: System namespaces first,
  then alphabetical, none unused.
- Qualify only a colliding occurrence, by its shortest unambiguous name.
- Put public members first and private nested types last.
