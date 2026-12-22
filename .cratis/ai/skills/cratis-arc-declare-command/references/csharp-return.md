<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-return.md -->
# What a command returns in C#

## Contents

- What `Handle` may return
- Consume a returned value on the server


## What `Handle` may return

Pick the return type from what the caller and the system need:

| The command must | `Handle` returns |
| --- | --- |
| Change state through a service; the caller needs nothing back | `void` or `Task` |
| Give the caller one value | `T`: the identity or a value the decision produced |
| Record a fact (Chronicle) | The event, or a collection of events |
| Record a fact and give the caller a value | A tuple `(event, value)` |
| Either succeed or refuse | `Result<TSuccess, ValidationResult>`, or `ValidationResult` alone when success carries nothing |
| Refuse as unauthorized from data the decision loaded | `Result<TSuccess, AuthorizationResult>` |
| Perform a further side effect | A tuple with an `ICommandOperation`, or `CommandOperations` for several |

To refuse a command, return a single `ValidationResult` for a business rule, or an `AuthorizationResult` that is not authorized. Give the `ValidationResult` error severity whenever the return also carries an operation: there a result below the command's blocking severity does not refuse. A response value handler can fail the command too: a failed aggregate commit result does, and so can a custom handler. An error DTO, a nullable event, an empty collection of events and a collection of `ValidationResult` do not refuse: the command succeeds.

The pipeline classifies the returned value. Values it consumes on the server never reach the caller.

| `Handle` returns | What the pipeline does |
| --- | --- |
| `void`, `Task` | No response. |
| `T`, `Task<T>`, `ValueTask<T>` | A value no handler consumes becomes `CommandResult<T>.Response`. |
| One `ValidationResult` (`Cratis.Arc.Validation`) | On an ordinary return, makes the result invalid, even at warning or information severity. When the return also carries an operation, Arc applies the command's validation severity threshold instead: a result below the blocking severity (a warning, by default) is dropped, the command succeeds and the operation runs. Use error severity for a refusal. |
| `ValidationResult[]`, `IEnumerable<ValidationResult>` | Not a refusal: no built-in handler consumes a collection, so it becomes the response and the command succeeds. In a tuple it counts as the unconsumed value, and a second one is a declaration fault. When the return also carries an operation, the collection is left out of the response and still does not refuse. Return one `ValidationResult`, or put the rules in a validator. |
| `AuthorizationResult` (`Cratis.Arc.Authorization`) | Not authorized: the command is refused as unauthorized. Authorized: consumed, and the command succeeds. Use it only when the verdict depends on data the decision loaded; otherwise declare the policy on the command. |
| `ICommandOperation` | Executed on the server after `Handle`; never the response (`cratis-arc-declare-operation` skill where installed). |
| `CommandOperations` | An explicit ordered batch of operations, possibly empty. |
| An event, a collection of events, `EventForEventSourceId` | Appended by the Chronicle integration (see [Chronicle commands](csharp-chronicle.md)). A wrapper with an `IdempotencyKey` is refused (`IdempotentAppendsNotSupported`); append keyed events through `IOccurrenceCommandExecutor`. |
| `ScheduledAppend(key, due, event)` (`Cratis.Arc.Chronicle.Commands`) | An event Chronicle appends at `due`, committed in the same transaction as the events returned beside it. A pending schedule with the same key is replaced. Events with personal or protected data cannot be scheduled. |
| `Result<TSuccess, TError>` (`Cratis.Monads`), a `OneOf` wrapper | The active alternative is processed by these same rules. Nested wrappers work, but `EventTags` and `Subject` must be elements of the outer tuple: inside a nested tuple or a tuple a wrapper selects, the command is refused with `ContextUpdateInSelectedTuple` and nothing is appended. |
| A tuple | Every non-null element is classified on its own; at most one unconsumed element becomes the response. |

```csharp
[Command]
public record ApplyDiscountCode(CartId CartId, DiscountCode Code)
{
    public Result<DiscountApplied, ValidationResult> Handle(IDiscounts discounts) =>
        discounts.Find(Code) is { } discount
            ? new DiscountApplied(CartId, discount.Percentage)
            : ValidationResult.Error("The discount code is not valid.", [nameof(Code)]);
}
```

A further side effect is returned, not performed in `Handle`. Pair the response with an operation in a tuple; Arc sends the first to the caller and executes the second in the pipeline:

```csharp
public record RecordCartEmptied(CartId CartId) : ICommandOperation
{
    public void Execute(IAuditTrail audit) => audit.CartEmptied(CartId);
}

[Command]
public record EmptyCart(CartId CartId)
{
    public (CartEmptied, RecordCartEmptied) Handle() =>
        (new CartEmptied(CartId), new RecordCartEmptied(CartId));
}
```

`ICommandOperation` is in `Cratis.Arc.Commands`; `Execute` takes its services as parameters and follows their signatures (`cratis-arc-declare-operation` skill where installed). Use a response value handler instead only when many commands return the same server-consumed type (see "Consume a returned value on the server").

- A single `ValidationResult` on the ordinary response path refuses the command; beside an operation only one at a blocking severity does. An error-named record in a `Result` is plain response data and leaves the command successful.
- With a compiler supporting native unions, `public readonly union DiscountOutcome(DiscountApplied, ValidationResult);` can be the declared return type. Only the active case is processed; declare nameable closed alternatives so the generator can emit metadata and the typed accessor. This does not enable union request binding or native-union `Provide`.
- Return `new CommandOperations([reserveStock, notifyWarehouse])` for two ordered `ICommandOperation` values, not a bare array. With operations present, validation collections are control values rather than response candidates.
- Two unconsumed tuple elements produce an exception-bearing result (`MultipleUnhandledTupleValues`), not a two-field response: return one record.
- A `null` return supplies no response. Never return `null` or an empty collection to signal a refusal.
- A result that is not successful never carries a response: Arc clears it. Do not design an error payload as the response type; report the failure as a `ValidationResult`.
- Do not return the read model the command affects. A returned read-model instance is plain response data: nothing refreshes it or keeps it in step with what queries serve. Return the identity or a value the decision produced, and let the caller query or observe the view.
- `ValidationResult.Information(...)`, `.Warning(...)` and `.Error(...)` take a message and optional member names.

## Consume a returned value on the server

Prefer a command operation for work a command triggers. Implement a response value handler only for an integration that must interpret a returned type for every command.

```csharp
public record StockAdjustment(Sku Sku, int Delta);

public class StockAdjustmentHandler(IStock stock) :
    ICommandResponseValueHandler,
    ICommandResponseValueHandler<StockAdjustment>
{
    public bool CanHandle(CommandContext context, object value) => value is StockAdjustment;

    public async Task<CommandResult> Handle(CommandContext context, object value)
    {
        var adjustment = (StockAdjustment)value;
        await stock.Adjust(adjustment.Sku, adjustment.Delta, context.CancellationToken);
        return CommandResult.Success(context.CorrelationId);
    }
}
```

- Implement both interfaces. The non-generic one does the work; the generic marker tells the proxy generator that the type is consumed on the server and is not the response.
- Every handler whose `CanHandle` matches runs, and their results are merged. Keep `CanHandle` free of side effects; it may run more than once.
- For values identified by an attribute rather than a type, declare `ICommandResponseValueHandlerForAttributed<TAttribute>` or `ICommandResponseValueHandlerForAttributedEnumerable<TAttribute>` instead of the typed marker.
- Handlers are discovered; they apply to model-bound commands only. Arc does not compensate work a handler performed.
