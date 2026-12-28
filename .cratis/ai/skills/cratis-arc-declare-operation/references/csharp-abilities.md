<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/references/csharp-abilities.md -->
# C#: invoke a modeled system ability

Use a typed interface for each modeled system. Implement it as a scoped `SystemAbilities` adapter; the operation receives the interface, not a service locator. For example:

```csharp
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.Abilities;

public interface IDispatch : ISystemAbilities
{
    Task Allocate(ReservationId id, CancellationToken token);
}

public sealed class Dispatch(IAbilityInvoker invoker, ICommandContextAccessor context)
    : SystemAbilities(invoker, context), IDispatch
{
    protected override string System => "Dispatch";
    public Task Allocate(ReservationId id, CancellationToken token) =>
        Invoke("Allocate", new Dictionary<string, object?> { ["id"] = id.Value }, token);
}

public record AllocateDispatch(ReservationId Id) : ICommandOperation
{
    public Task Execute(IDispatch dispatch, CancellationToken token) => dispatch.Allocate(Id, token);
}
```

Register `builder.Services.AddScoped<IDispatch, Dispatch>();` and supply the host's `IAbilityInvoker` (Arc supplies none). Its `Task<AbilityInvocationResult> Invoke(AbilityInvocation invocation, CancellationToken cancellationToken)` dispatches `System`, `Ability` and `Inputs` to the provider with `IdempotencyKey` and `Causation`. Return `AbilityInvocationResult.ReturnedWith()` (or pass a return value) when the ability did its work, and `AbilityInvocationResult.FailedWith(reason)` only when it could not. A `failed` outcome makes the adapter throw `AbilityInvocationFailed`, and a thrown invoker exception propagates. Let either escape `Execute` to fail the command; compensation then follows the commit disposition. If either escapes `Compensate`, Arc records a failed compensation; it does not replace the original failure, and Arc still attempts the remaining eligible compensators within the budget. Catching and swallowing it inside `Compensate` records the compensation as completed and hides the failure. `FailedWith` reports that the invocation failed, not that the provider made no change, so keep the reversal safe to run anyway. Report any other declared business outcome as `new AbilityInvocationResult("<outcome>")`: `Invoke` returns it instead of throwing, so have the adapter method return it. The operation can inspect it and act (for example, throw to fail the command); that works at runtime, but Screenplay then cannot extract that phase as `invokes`. Do not use returned data as an operation receipt.

Call `Invoke` only from an operation's `Execute`, `Compensate` or `AfterCommit`; when no operation phase is running it throws `InvalidCommandOperation`. `AfterCommit` is an in-process hook, not durable delivery. Its key distinguishes the correlation, operation index/type, phase, system/ability and call ordinal; a retry as another command still needs the business reservation ID. Causation includes `command`, `correlationId`, `operation` and `phase`. To reverse an allocation, expose a separate release ability and call it in `Compensate` with the original ID. For Screenplay discovery keep each statement of a phase a direct (optionally awaited or returned) call on an `ISystemAbilities` parameter using operation inputs; any other statement, such as a branch on a result, leaves that phase unextracted. Test the adapter with a recording invoker to check the input map, causation and distinct execution/reversal keys.
