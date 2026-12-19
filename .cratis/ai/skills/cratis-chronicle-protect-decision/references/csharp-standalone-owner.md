<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp-standalone-owner.md -->
# Complete as owner and run nested invocations in C#


## Complete as owner

In a custom orchestrator (not an Arc handler), use the native `Cratis.Chronicle.Transactions.UnitOfWork` and open enforcement **before** any enrollment:

```csharp
using var unit = (UnitOfWork)eventStore.UnitOfWorkManager.Begin(correlationId);
using var frame = unit.EnforceReadProtection();
var owner = unit.ClaimDecisionReadCommitOwnership();
try
{
    var read = await reads.GetFor<TripCapacity>(unit, source.Value);
    if (read.Instance is not { Available: > 0 })
    {
        await unit.RollbackAsOwner(owner);
        return false;
    }
    unit.AddEvent(EventSequenceId.Log, source, new SeatReserved(), Causation.Unknown());
    await unit.CommitAsOwner(owner);
    return unit.IsSuccess;
}
catch
{
    if (!unit.IsCompleted) await unit.RollbackAsOwner(owner);
    throw;
}
```

`Causation` is in `Cratis.Chronicle.Auditing`. Inspect `unit.GetDecisionConflicts()` on a refused commit; don't translate every failure into “no seats.” Set `ChronicleOptions.UnitOfWorkLifecyclePolicy` to `UnitOfWorkLifecyclePolicy.Strict` to reject staging during or after completion even outside enforced units (default `Compatibility`).

In a request owned by Chronicle ASP.NET Core middleware, obtain `HttpContext.Features.Get<IUnitOfWorkCompletionFeature>()` (`Cratis.Chronicle.AspNetCore.Transactions`); require the feature, then `var unit = await feature.CommitAsync();` **before writing the response**. Inspect `unit.IsSuccess` and conflicts. Don't claim the request's unit yourself.

## Run a nested invocation under the frame

Under an enforced frame, raw reads and `GetDetached` are refused unless the frame's unit opens a read allowance: `using var allowance = unit.AllowReads(ReadAllowance.Advisory, "shown to the dispatcher only");` (`Cratis.Chronicle.Transactions`; the reason must be non-empty). `Advisory` guards nothing; `Contributed` is for a read you enroll with `unit.EnrolContributedRead(...)` before using its value. Neither permits an immediate append.

Allowances follow the async flow, so a nested invocation your host runs under the same frame (one handler invoking another) would inherit the caller's allowance. Suspend it for the nested invocation:

```csharp
using (unit.SuspendReadRegions())
{
    await RunNestedInvocation();
}
```

Inside the suspension, reads are refused as if no region were open; regions the nested invocation opens itself apply as usual. Disposal restores the caller's regions without ending protection or removing any enrolled guard. Suspensions nest. Call it on the frame's unit; another unit throws `ReadProtectionUnitMismatch`. Arc's command pipeline already does this for nested commands.
