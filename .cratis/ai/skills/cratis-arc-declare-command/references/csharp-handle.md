<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-handle.md -->
# Declare a command and its Handle in C#

## Contents

- The default: a command with `Handle`
- Dependencies and `Provide`
- Server-generated values



Prerequisite: the `Cratis.Arc` package (or `Cratis`, which adds the Chronicle integration). `[Command]` and `[ProtocolOnly]` are in `Cratis.Arc.Commands.ModelBound`: write `using Cratis.Arc.Commands.ModelBound;` in every command file unless the project references the `Cratis` package, which supplies it as a global using. Names in the examples are illustrative. In an ASP.NET Core host call `builder.AddCratisArc()` before `builder.Build()` and `app.UseCratisArc()` before `app.Run()`. For Arc with Chronicle use `builder.AddCratis()` and `app.UseCratis()` instead.

## The default: a command with `Handle`

A command is a record marked `[Command]` with one public instance `Handle()` method. Arc discovers it, exposes it over HTTP POST, and runs it through the command pipeline. Put it in the slice that owns the change.

```csharp
using System;
using Cratis.Concepts;
using Cratis.Arc.Commands.ModelBound;

namespace Shop.Carts.AddingItems;

[Command]
public record AddItemToCart([property: System.ComponentModel.DataAnnotations.Key] CartId CartId, Sku Sku, Quantity Quantity)
{
    public CartLineId Handle(ICartService carts) => carts.AddItem(CartId, Sku, Quantity);
}

public record CartId(Guid Value) : ConceptAs<Guid>(Value);
public record CartLineId(Guid Value) : ConceptAs<Guid>(Value);
public record Sku(string Value) : ConceptAs<string>(Value);
public record Quantity(int Value) : ConceptAs<int>(Value);
public interface ICartService { CartLineId AddItem(CartId cart, Sku sku, Quantity quantity); }
```

- The record's properties are the request body; use concepts (`ConceptAs<T>`) rather than primitives. Arc serializes a concept as its underlying value.
- `Handle` is a public instance method on the command itself. There is no separate handler class: a public instance `Handle` on a type without `[Command]` that takes a `[Command]` type as a parameter is an analyzer error (static classes and types named `*Extensions`, `*Helper` or `*Helpers` are skipped), and a static or non-public `Handle` on the command does not count.
- Coming from a request and handler pair, merge them: the request becomes the command record, the handler body becomes `Handle`, constructor dependencies become `Handle` parameters, and pipeline behaviours become command filters. Do not keep a handler class that `Handle` forwards to.
- `Handle` may be synchronous or return `Task`, `Task<T>` or `ValueTask<T>`. Follow the collaborator's actual signature: call a synchronous method synchronously, and `await` only what returns a task. Do not invent an asynchronous overload or a `CancellationToken` parameter the collaborator does not declare.
- Parameters of `Handle` are resolved from the command's service scope; register the services in the host as usual.
- One command type has exactly one handler; a second fails startup with `MultipleCommandHandlersForSameCommandType`.

Decide where each part of the work goes before writing `Handle`:

| Need | Put it in |
| --- | --- |
| Read state the decision depends on | A read-model parameter of `Handle` (or of `Provide`) |
| Acquire or combine data first, from read models and services, including a service called with data taken from a read model | `Provide()`, received as a `Handle` parameter |
| Refuse because of that data | `Result<T, ValidationResult>` from `Provide` or `Handle` |
| The one change the command is named for | `Handle`, through the owning service or a returned event |
| A further side effect (audit entry, notification, external call) | A returned `ICommandOperation`, in a tuple beside the response |

To record events instead of calling a service, read [Chronicle commands](csharp-chronicle.md). To decide from the raw events of a stream or through an aggregate root, read [decide from event history](csharp-history.md). To expose a command from an MVC controller, read [controller commands](csharp-controller.md).

## Dependencies and `Provide`

Add `Provide()` when the decision first needs data acquired or combined, from read models and services alike, including a service called with data taken from a read model: `Provide` acquires, `Handle` decides from what it is given. Prefer it to loading inside `Handle` or a validator, so `Handle` can be exercised with plain values. A state rule over a single read model needs no `Provide`: take the read model in `Handle` and refuse there. `Provide` may itself refuse when something cannot be acquired. Under read protection `On`, read-model parameters of both are enrolled in the unit of work, so a concurrent append between read and write refuses the command. `Provide` runs after authorization, validation and filters pass, and before `Handle`; it never runs for a validate-only request. Its return value is matched to `Handle` parameters by type.

```csharp
[Command]
public record ApplyShippingRate(CartId CartId, PostalCode Destination)
{
    public Result<ShippingRate, ValidationResult> Provide(IShippingRates rates) =>
        rates.Find(Destination) is { } rate
            ? rate
            : ValidationResult.Error("We do not ship to that destination.", [nameof(Destination)]);

    public ShippingRateApplied Handle(ShippingRate rate) => new(CartId, rate.Amount);
}
```

When nothing can be missing, return the value directly (`public ShippingRate Provide(IShippingRates rates) => rates.For(Destination);`). `Provide` is synchronous or asynchronous to match the lookup it calls: return `Task<T>` and take a `CancellationToken` only when that lookup is itself asynchronous.

| `Provide` returns | Effect |
| --- | --- |
| A value, `Task<T>`, `ValueTask<T>` | Passed to the `Handle` parameter of that type. |
| A tuple | Each element feeds the parameter of its type. |
| `ValidationResult.Error(...)`, typically through `Result<T, ValidationResult>` | The command is refused as invalid; `Handle` does not run. |
| An `AuthorizationResult` that is not authorized | The command is refused as unauthorized. |
| `IEnumerable<ValidationResult>` or a `CommandResult` | Merged as control feedback, not a handler argument. Unauthorized, exception or blocking validation feedback stops execution; nonblocking feedback is dropped. |
| Throws | The result carries the exception. |

- `CancellationToken` is supplied by Arc in both methods, never from dependency injection: the request-aborted token over HTTP, or the token the in-process caller passed.
- `Provide` prepares input; it is not a response and not a place for writes. Keep the write in `Handle`, in a returned operation or in a returned event.
- A provided value that no `Handle` parameter consumes is a mistake.
- Each provided value is consumed once: a parameter takes the first unconsumed value its type is assignable from. Arc binds parameters in declaration order, except that the Chronicle integration binds a parameter another one depends on first (the source of a `[LookUpBy]`, for example). Two parameters of one type therefore bind by binding order and by the order the values were provided. Give each provided value its own record or concept type so order never decides.
- A `Handle` parameter is filled in this order: a `[GeneratedValue]` capture, the cancellation token, a provided value, then a parameter resolver or the service container. A provided value never fills a `[GeneratedValue]` parameter or the cancellation token. A provided value that matches a caller-keyed read-model parameter (`[LookUpBy<TKeyProvider>]`) is always refused with `InvalidLookUpBy`. When the command declares a sibling lookup, the source parameter of that lookup and every parameter carrying `[LookUpBy]` are acquired by the resolver even when a provided value fits. Without a sibling lookup, a matching provided value fills a parameter with a property-based `[LookUpBy]` and the lookup does not run, so do not provide a value of a type you also look up.
- For a value many commands need, register a scoped service and take it as a parameter instead of repeating `Provide`.

## Server-generated values

Let the server allocate a value only when the application, not the caller, owns it. The value type declares how it is made by implementing `IGeneratable<TSelf>` (`Cratis.Concepts`) with a static `New()`; the command asks for it as a `Handle` parameter.

```csharp
public record CartId(Guid Value) : ConceptAs<Guid>(Value), IGeneratable<CartId>
{
    public static CartId New() => new(Guid.NewGuid());
}

[Command]
public record OpenCart(CustomerId Customer)
{
    public CartId Handle([GeneratedValue] CartId cartId, ICartService carts)
    {
        carts.Open(cartId, Customer);
        return cartId;
    }
}
```

- The value is a parameter, not a command property, so it is absent from the request body and from the generated proxy.
- Implement `IGeneratableInContext<TSelf>` (`New(GenerationContext context)`) when the strategy needs the command's received time or tenant; Arc then always calls the context form.
- The capture name defaults to the parameter name. Pass a name (`[GeneratedValue("cart")]`) only when scenarios must survive a parameter rename; names are case-sensitive and unique per command.
- Arc generates after `Provide` allows the command to continue, then validates the value against its concept rules. Any failing rule, at any severity, is a server fault (`GeneratedValueRejected`), not a caller refusal. Never log the rejected value.
- `CommandContext.GeneratedValues.Get<CartId>("cartId")` reads a capture.
- With the Chronicle integration a generated identity is guarded: the event source must be empty when events are appended to it. Use `[GeneratedValue(Freshness = GeneratedValueFreshness.Unguarded)]` only for a destination that is meant to exist already.
- Generation does not make a command idempotent. Keep caller-selected references as command properties.
