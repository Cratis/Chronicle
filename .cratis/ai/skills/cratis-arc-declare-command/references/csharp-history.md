<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-history.md -->
# C#: decide from event history

## Contents

- Stream decision
- Aggregate root
- Aggregate root catalog
- Failures

Prerequisite: `references/csharp-chronicle.md`. The default stays a read model as a `Handle` parameter under read protection; see `cratis-chronicle-protect-decision`. Use the two alternatives here only when the rule is easier to state over the raw events of one stream, or as methods on an entity.

## Stream decision

Use it when the rule inspects the raw events of one short stream. `Provide` reads the stream; `Handle` appends through the decision, which guards the append with the revision that was read. A competing write to that stream after the read rejects the command.

```csharp
using Cratis.Arc.Chronicle.Streams;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Arc.Validation;
using Cratis.Monads;

[Command]
[EventSourceType("reports")]
[EventStreamType("approval")]
[EventStreamId("{Owner}:{Month}")]
public record ApproveReport(ReportId ReportId, string Owner, string Month)
{
    public Task<StreamDecision> Provide(IStreamReads reads) => reads.ForCommand();

    public Result<EventsWithConcurrencyScopes, ValidationResult> Handle(StreamDecision decision) =>
        decision.Has<ReportApproved>()
            ? ValidationResult.Error("The report is already approved.", [nameof(Month)])
            : decision.Append(new ReportApproved());
}
```

`ReportId` derives from `EventSourceId<Guid>`. `IStreamReads` and `IEventRoutes` need no registration.

| Member | Use |
| --- | --- |
| `IStreamReads.ForCommand()` | Reads the event source and route the command declares. The default. |
| `IStreamReads.Stream(id, route)` | Reads another route, built with `IEventRoutes.For<TSource>(stream).WithStreamId(streamId)` or `new EventRoute(sourceType, streamType, streamId)`. |
| `IStreamReads.StreamType(id, route)` | Guards every stream ID of that stream type for the source; the append still goes to the route's stream ID. |
| `decision.Has<TEvent>()`, `EventsOf<TEvent>()`, `Events`, `IsEmpty`, `Tail` | Inspect what was read. `IsEmpty` means the stream had no events; the first append is then guarded against a competing first event. |
| `decision.Append(events)` | Returns `EventsWithConcurrencyScopes` for `Handle`. With no events it returns nothing and guards nothing. |
| `CommandContext.GetEventRoute()` | The route the pipeline resolved for the command. |

- The whole stream is read on every execution: keep it short. For state folded from many events, use a read model instead.
- Refuse through a `ValidationResult`. An empty `Append` succeeds without recording.
- Return one stream decision per event source. Two decisions for different stream IDs of the same source do not both hold; use `StreamType` or split the command.
- The returned scope replaces automatic concurrency capture: remove `concurrency: true` from the routing attributes on such a command.
- Under read protection, do not combine a stream decision with a whole-source read model of the same source: Arc refuses with `ExplicitScopeDoesNotCoverReads`.

## Aggregate root

Use it when an entity's rules read best as methods over its own history. Derive from `AggregateRoot` (`Cratis.Arc.Chronicle.Aggregates`), keep state in `On` methods, and take the aggregate as a `Handle` parameter. Arc loads it for the command's event source and replays its handled events first. Every injected aggregate parameter uses the command's event source: a second parameter of the same type is the same instance, with the same state and `Failed` results, not another identity. Load any other identity with `IAggregateRootFactory.Get<T>(…)`.

```csharp
using Cratis.Arc.Chronicle.Aggregates;

public class Order : AggregateRoot
{
    int _quantity;

    public async Task AddItem(ProductId product, Quantity quantity)
    {
        if (quantity <= 0 || quantity > 100 - _quantity)
        {
            Failed("The order holds at most 100 items");
            return;
        }

        await Apply(new ItemAdded(product, quantity));
    }

    public void OnItemAdded(ItemAdded @event) => _quantity += @event.Quantity;
}

[Command]
public record AddItemToOrder(OrderId OrderId, ProductId Product, Quantity Quantity)
{
    public async Task<AggregateRootCommitResult> Handle(Order order)
    {
        await order.AddItem(Product, Quantity);
        return await order.Commit();
    }
}
```

`OrderId` derives from `EventSourceId<Guid>`; `ProductId` and `Quantity` are plain concepts, so `OrderId` is the only event-source candidate.

- Always await `Apply`. It enrols the event and runs the matching `On` method. Do not also return the event from `Handle`.
- Change state only in `On` methods: they run for replayed and for new events. Keep them free of external calls and further appends.
- `Failed` records a validation result; it does not throw. Stop the method after calling it.
- Return the result of `Commit()`. A handler that returns nothing lets the pipeline commit applied events without seeing `Failed` results.
- `Commit()` commits the whole command transaction. Return straight after it; a later failure cannot undo it.
- Never call `Commit()` in a command whose `Handle` can return a command operation: it throws `InvalidCommandOperation`. The pipeline commits there after the operation ran, and that deferred commit does not see `Failed` results, so make the refusal in the handler before returning the operation (`cratis-arc-declare-operation` where installed).
- The aggregate guards its own history: a concurrent append to it rejects the commit. It does not guard read models or other aggregates the command uses.
- Without `[EventSource<TSource>]`, an existing aggregate guards only the event types it handles. A new aggregate, or one with no handler methods, guards every event type on its event source ID, so two competing creations cannot both commit.
- A subject declared on or returned by the command does not reach events the aggregate applies. Those events take their subject from the event's own subject metadata; see "Subject and tags" in `references/csharp-chronicle-record.md`.
- There are no snapshots: every command replays the handled history, so keep it bounded.

## Aggregate root catalog

| Member | Purpose |
| --- | --- |
| `Apply(event)` | Enrol an event and run its `On` method. |
| `Failed(message, severity)` | Record a refusal. `Error` (the default) blocks `Commit()`; `Warning` and `Information` are reported without blocking. |
| `Commit()` | Commit and return `AggregateRootCommitResult`: `IsSuccess`, `Events`, `SequenceNumbers`, `ValidationResults`, `ConstraintViolations`, `ConcurrencyViolations`, `Errors`, and `IsRetryable` with `RetryAfter` when the kernel refused the commit temporarily without writing. Arc turns it into the command result (a temporary refusal alone answers 503). |
| `IsNew` | True when the aggregate has no history. |
| `OnActivate()` | Override to run code after the history was replayed. |
| `void` or `Task` `On…(TEvent)` / `On…(TEvent, EventContext)` | Event handlers. The first parameter's event type selects the method; the name is free. |
| `[EventSource<TSource>]`, optionally with a stream name | Binds the aggregate to one event source definition and stream: only that stream's events are replayed and guarded. Without it, every handled event for the event source ID in any stream is replayed. |
| `IAggregateRootFactory.Get<T>(id, streamId, eventSourceType)` | Load an aggregate for another identity, or outside a command. Loading two aggregates does not make one decision over both: collect every `Commit()` result. |

A constructor may take registered services. A read model injected there is a dependency, not replayed state, and is not updated by `Apply`. It is resolved from the command's context: loading the aggregate through `IAggregateRootFactory` with another ID does not rekey it.

## Failures

| Exception or refusal | Cause | Do |
| --- | --- | --- |
| `StreamDecisionRequiresSpecificRoute` | The read has an unspecified event source ID, every stream type, or the default stream ID | Declare the stream type and stream ID on the command or route. |
| `EventRoutingContradictsEventSource` | A stream name the event source definition does not declare, or metadata contradicting it | Use a declared stream. |
| `UnableToResolveAggregateRootFromCommandContext` | The command's event source ID is declared but unusable, for example unspecified | Supply a usable identity before the aggregate is resolved. |
| `AggregateRootContradictsEventSource` | An aggregate with `[EventSource<TSource>]` names a stream the definition does not declare, is loaded through `Get<T>` with another event source type, or carries an `[EventStreamType]` that differs from the declared stream's | Make the declaration, the `Get<T>` arguments and the attribute agree with the event source definition. |
| `ReadAndAggregateOnSameSource` (analyzer `ARCCHR0033`) | Under read protection `On`, a protected read model and an aggregate guard the same source | Decide from the aggregate, or mark an advisory read `[Unprotected("reason")]`. A protected read of a different source is allowed beside the aggregate and adds its own guard. |
