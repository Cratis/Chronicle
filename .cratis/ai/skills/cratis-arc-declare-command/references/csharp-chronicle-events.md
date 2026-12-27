<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp-chronicle-events.md -->
# Return events from a command in C#

## Contents

- Return the event
- Which event source receives the events
- Refuse without recording
- Events for another event source
- Server-allocated identity



Prerequisite: the `Cratis` package (Arc with its Chronicle integration). Read `references/csharp.md` first; this file adds only what changes when `Handle` returns events.

## Return the event

Return the fact from `Handle`. Arc resolves the event source, enrols the event in the command's transaction and appends it once when the command succeeds. Do not also append it through the event log.

```csharp
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Events;

namespace Bank.Accounts.Opening;

public record AccountId(Guid Value) : EventSourceId<Guid>(Value)
{
    public static AccountId New() => new(Guid.NewGuid());
    public static implicit operator AccountId(Guid value) => new(value);
}

[EventType]
public record AccountOpened(OwnerName Owner);

[Command]
public record OpenAccount(AccountId AccountId, OwnerName Owner)
{
    public AccountOpened Handle() => new(Owner);
}
```

- Mark every event with the parameterless `[EventType]`; its ID is then the type name. Pass an explicit string ID only to keep a stored ID stable across a type rename, to resolve a name collision, or to match an ID another system already publishes.
- Type the identity as a concept deriving from `EventSourceId<T>` on the command, not a raw `Guid` or `string`: the typed property is what selects the event source, and a plain `ConceptAs<Guid>` does not.
- The event is the result. Do not wrap it in a separate response record; when the caller also needs a value, return a tuple.

When the command creates the entity and chooses its identity, return the identity beside the event. The ID addresses the event and is the caller's response:

```csharp
[Command]
public record OpenAccount(OwnerName Owner)
{
    public (AccountId, AccountOpened) Handle()
    {
        var accountId = AccountId.New();
        return (accountId, new AccountOpened(Owner));
    }
}
```

| `Handle` returns | What Chronicle does |
| --- | --- |
| An `[EventType]` event | Appended to the command's event source. |
| `IEnumerable<object>` of events | Appended atomically. Order is kept per event source, not across sources ("Events for another event source" below). |
| `EventForEventSourceId`, or a collection of them | Appended atomically to the ID each value carries, in order per event source. |
| `EventsWithConcurrencyScopes` | Ordered cross-source events with exact, labelled concurrency scopes. |
| `IEnumerable<object>` of events and `ScheduledAppend`s | The events are appended now and each `new ScheduledAppend(key, due, @event, eventSourceId?)` (`Cratis.Arc.Chronicle.Commands`) is scheduled in the same transaction; the kernel appends it once when due. Reusing a key replaces the pending schedule. At least one event must be appended now, and event types with personal or protected data cannot be scheduled. |
| Tuple `(event, value)` | The event is appended; the value becomes the response. |
| Tuple containing an `EventSourceId` and an event | The ID selects the event source and becomes the response. |
| Tuple `(event, EventTags)` | The tags attach to every returned event. Keep `EventTags` and `Subject` in the outer tuple: in a nested tuple or one a wrapper selects, the command is refused (`ContextUpdateInSelectedTuple`). |
| Tuple `(event, Subject)` | The subject attaches as compliance metadata. |
| `CompleteStream` | Closes a non-default stream after the events commit. |
| `Result<TEvent, ValidationResult>` | The event is appended, or the blocking validation result refuses the command and rolls back the pending events. |

Which of these to pick, next to the returns that record nothing, is in [What `Handle` may return](csharp-return.md#what-handle-may-return).

Returned events commit together and roll back together. An immediate event-log append, an explicit early commit and an external service call are outside that boundary; see [Transaction boundary](csharp-chronicle-record.md#transaction-boundary).

## Which event source receives the events

1. `ICanProvideEventSourceId.GetEventSourceId()` wins.
2. Otherwise the first public property that is an `EventSourceId`, derives from `EventSourceId<T>`, or carries Chronicle's `[Key]` (`Cratis.Chronicle.Keys`). The typed and attributed forms have equal priority and never form a composite: declare exactly one candidate. On a positional record, Chronicle's `[Key]` may sit on the parameter.
3. With no candidate Arc generates a new identity, which suits creation only.

The default is an identity concept deriving from `EventSourceId<T>`, shared by the command, the events and the read models. A property named `Id` alone selects nothing. Chronicle's `[Key]` selects the event source; `[Key]` from `System.ComponentModel.DataAnnotations` selects only the Arc command key.

When two identities could own the history, name the owner instead of relying on property order:

```csharp
[Command]
public record TransferFunds(AccountId From, AccountId To, Amount Amount) : ICanProvideEventSourceId
{
    public EventSourceId GetEventSourceId() => From;

    public FundsWithdrawn Handle() => new(To, Amount);
}
```

A returned `EventSourceId` addresses the returned events and becomes the response, but it arrives after dependencies were loaded: it never reloads a read model or retargets an aggregate. A returned raw `Guid` is only a response.

An identity created inside `Handle`, such as `new AccountId(Guid.NewGuid())`, is not a generated value and is not guarded: when the source already holds events, the returned events extend that history. When creation must refuse an occupied source, take the identity as a `[GeneratedValue]` parameter ("Server-allocated identity" below).

Queries never use this resolution. A query argument is bound by name, and Chronicle's `[Key]` on it selects nothing: filter by the argument explicitly.

## Refuse without recording

A business rule decided in `Handle` returns `Result<TEvent, ValidationResult>` (`Cratis.Monads`, `Cratis.Arc.Validation`): the event, or a failure. Never return a nullable event or an empty collection, since returning no events does not fail the command, and keep a decision that needs loaded state out of a validator class: take the read model as a `Handle` parameter, or acquire it in `Provide`.

A single `ValidationResult` is the business refusal; give it error severity when the return also carries an operation, where a result below the command's blocking severity does not refuse (an unauthorized `AuthorizationResult` refuses as unauthorized). An error DTO as the other `Result` alternative is response data: the command succeeds, and events already pending in its transaction commit.

```csharp
[Command]
public record WithdrawFunds(AccountId AccountId, Amount Amount)
{
    public Result<FundsWithdrawn, ValidationResult> Handle(AccountBalance balance) =>
        balance.Available >= Amount
            ? new FundsWithdrawn(AccountId, Amount)
            : ValidationResult.Error("The account does not hold that amount.", [nameof(Amount)]);
}
```

Input rules (presence, format, range) go in a dependency-free validator. A validator over a read model is an opt-in early-feedback hint that guards nothing; repeat the rule here. Under read protection `On`, the read-model parameter is enrolled in the unit of work, so a concurrent append refuses the command: `cratis-chronicle-protect-decision` skill.

## Events for another event source

```csharp
public IEnumerable<EventForEventSourceId> Handle() =>
[
    new(From, new FundsWithdrawn(To, Amount)),
    new(To, new FundsDeposited(From, Amount))
];
```

`EventForEventSourceId` is in `Cratis.Chronicle.EventSequences`. Use it only when an event belongs to a different source than the command's own.

- **Order.** The values commit atomically and in the order returned, also across event sources. Older Arc packages group them by event source, so `A1, B1, A2` can commit as `A1, A2, B1`; check the release notes of the resolved version before relying on the order.
- **Occurrence time.** Set `Occurred` on the value to record when a fact happened, for an import or a backfill: `new(AccountId, new FundsDeposited(From, Amount)) { Occurred = creditedAt }`. Left unset, the event carries the append time.

## Server-allocated identity

`[GeneratedValue]` on an identity parameter (see [Server-generated values](csharp-handle.md#server-generated-values)) works with returned events:

```csharp
[Command]
public record OpenSavingsAccount(OwnerName Owner)
{
    public (AccountId, EventForEventSourceId) Handle([GeneratedValue] AccountId accountId) =>
        (accountId, new EventForEventSourceId(accountId, new AccountOpened(Owner)));
}
```

The generated identity is guarded: the whole event source has to be empty when returned events target it, so a collision refuses the command instead of merging histories. The guard does not cover an immediate event-log append, an external store or an ID the client supplied.
