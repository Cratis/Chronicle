<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/references/csharp.md -->
# C#: reserve a seat before commit

In an Arc-configured `Cratis.Arc` server, place the command and its operation in the same feature. Names are illustrative. Give the operation immutable business inputs; register the provider, not an executor. In this example `ReservationId` and `SeatId` are application concepts wrapping a `Guid`.

```csharp
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;

public interface ISeatHolds
{
    Task Hold(ReservationId id, SeatId seat, CancellationToken token);
    Task Release(ReservationId id, CancellationToken token);
}

[Command]
public record ReserveSeat(ReservationId Id, SeatId Seat)
{
    public HoldSeat Handle() => new(Id, Seat);
}

public record HoldSeat(ReservationId Id, SeatId Seat) : ICommandOperation
{
    public Task Execute(ISeatHolds holds, CancellationToken token) => holds.Hold(Id, Seat, token);
    public Task Compensate(ISeatHolds holds, CancellationToken token) => holds.Release(Id, token);
}
```

Before `Build()`, register your implementation: `builder.Services.AddScoped<ISeatHolds, SeatHolds>();`. Bind the caller-supplied ID to the tenant, owner and seat. Reject conflicting reuse. Release only this attempt's pending hold; absence is success and a finalized reservation must be protected. A provider can accept a hold and then lose its acknowledgement.

## Declaration and binding

Declare exactly one `Execute`, at most one `Compensate` and optionally one `AfterCommit` for work that is only safe after the command committed and succeeded. `AfterCommit` runs at most once and is not durable; use a reactor for guaranteed delivery. Its hooks share the cooperative `CommandOperationOptions.AfterCommitTimeout` budget (30 seconds by default); a hook the deadline prevents or outlasts reports `BudgetExpired`. Failure or expiry appears in `result.HasPostCommitOperationFailures` and the affected outcome's `AfterCommit` without changing the committed outcome.

Each method is a public, concrete, nongeneric instance method returning `void`, `Task` or `ValueTask`; never `async void`. Omit `Compensate` only when there is no business reversal. Arc resolves required service parameters for all declared methods before any invocation. Each accepts at most one `CancellationToken`; only compensation can also take one `CommandOperationFailure`. Don't overload methods, use by-reference, pointer, optional or `params` arguments, or inject a service locator (`IServiceProvider`, `IServiceScope`, `IServiceScopeFactory`).

Build diagnostics: ARC0016 flags invalid methods; ARC0017 rejects bare operation collections; ARC0018 requires the operation and its containing types to be accessible to generated code (public/internal, not generic or file-local). Prefer typed generated invokers; Arc validates a reflection fallback when generated metadata is unavailable.

## Return shapes

- Return the concrete operation or `ICommandOperation`; reference and value types are supported. For example, `public HoldSeat? Handle() => AlreadyHeld ? null : new(Id, Seat);` skips execution on the null path. Don't hide the declaration behind `object`.
- For several seats, `public CommandOperations Handle() => [new HoldSeat(Id, Seat), new HoldSeat(OtherId, OtherSeat)];`. `new CommandOperations(sequence)` copies the enumerable; `CommandOperations.Create(span)` accepts a `ReadOnlySpan<ICommandOperation>`. Membership is fixed, null entries invalid, `[]` and `default(CommandOperations)` empty. Nullable batches are absent when null. Plain arrays/enumerables do not run as batches.
- To echo the identifier, `public (ReservationId Response, HoldSeat Operation) Handle() => (Id, new(Id, Seat));`. Tuples may contain multiple server-handled values but at most one client value. Operations are excluded from the proxy contract. In `Result`/`OneOf` only the active branch is classified; for example a success branch can contain this tuple while a rejection contains no operation. `Task<T>`/`ValueTask<T>` handlers are awaited before classification.
- With the Arc Chronicle integration configured, give the command its `EventSourceId` and return a registered event alongside the operation, e.g. `public (SeatReserved Event, HoldSeat Operation) Handle() => (new(Seat), new(Id, Seat));`. After authorization, validation, `Provide` and the decision, Arc plans operations and handles controls and returned effects. `TransactionalCommandScope` enrolls the returned event before execution and completes the transaction afterward. A known append rejection permits reversal; an uncertain commit does not. Never explicitly commit inside the operation boundary.

## Recovery and specialized integrations

Read [recovery, scope contracts and pipeline specs](csharp-recovery.md) when testing a failure or integrating storage. For a modeled external system, use [system abilities](csharp-abilities.md) rather than duplicating invocation metadata in provider calls.

## Not supported in this SDK

- Execution receipts, nested commands and parallel/detached participation. A command started through the same host's pipeline from inside `Execute` (for example via `ICommandPipeline`) inherits the active command frame, so it is refused and does not run. When Arc's nesting guard records the attempt, the outer command fails after that operation returns even if the operation ignored the child's result. From `Compensate`, the attempt is recorded as a failed compensation. Instead decide the whole flat batch in `Handle`: take the provider's request key from the command as a caller-supplied business identifier that a retry reuses, pass it into the operation, and return the event and response beside the operation as in the return shapes above. A `[GeneratedValue]` `Handle` parameter shares one value between the event, response and operation within one execution, but a resubmission resolves it again and can get a different value, so do not use it alone as the provider's deduplication key. Represent a provider-assigned result in a separate decision.
- Durable compensation, retry or atomicity across arbitrary provider/database writes — reconcile against provider and storage records, or react idempotently to a committed fact.
- Client-visible recovery observations — store the backend result under an application-owned invocation ID; do not infer a reversal from a failed HTTP call.
