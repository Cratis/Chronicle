<!-- cratis-ai-managed: skills/cratis-chronicle-reduce-state/references/csharp.md -->
# Reducers in .NET

## Contents

- Default form: self-reducing read model
- Common mistakes
- Method rules
- Separate reducer class
- Redacted events
- Id, event sequence and active flag
- Passive read model
- Filters
- Batch method
- Replay hooks
- Partition concurrency
- Discovery, registration and ownership
- Operate
- Specifications
- Analyzer diagnostics
- Not supported in this SDK

Names are illustrative; use the application's own domain language.

## Default form: self-reducing read model

In an ASP.NET Core host with `Cratis.Chronicle.AspNetCore`, call `builder.AddCratisChronicle()` before building and run the host with automatic middleware enabled (the default). Configure the connection and event store as in `cratis-chronicle-connect-application`; the process must stay connected for active delivery. Enable nullable reference types.

Put public static `Reduce` methods on the read model. No interface, attribute or separate class is needed; discovery finds the model through those methods.

```csharp
using Cratis.Chronicle.Events;

[EventType] public record AmountDeposited(decimal Amount);
[EventType] public record AmountWithdrawn(decimal Amount);
[EventType] public record AccountClosed;

public record AccountBalance(decimal Balance, int RejectedWithdrawals)
{
    public static AccountBalance Reduce(AmountDeposited deposited, AccountBalance? current) =>
        (current ?? new(0, 0)) with { Balance = (current?.Balance ?? 0) + deposited.Amount };

    public static AccountBalance? Reduce(AmountWithdrawn withdrawn, AccountBalance? current)
    {
        if (current is null) return current;                       // ignore: nothing to withdraw from
        return withdrawn.Amount > current.Balance
            ? current with { RejectedWithdrawals = current.RejectedWithdrawals + 1 }
            : current with { Balance = current.Balance - withdrawn.Amount };
    }

    public static AccountBalance? Reduce(AccountClosed closed, AccountBalance? current) => null;   // remove
}
```

Read the result through the read-model API (`cratis-chronicle-project-view` and, with Arc, `cratis-arc-expose-query`). With Arc the same record may carry `[ReadModel]`; `Reduce` methods are never exposed as queries.

## Common mistakes

- On the self-reducing model, use static `Reduce` methods, not instance handlers.
- Return `current` to ignore an event; `null` removes the state.

## Method rules

| Rule | Detail |
| --- | --- |
| Shape | `public static` non-generic `Reduce(TEvent @event, TModel? current)` or `Reduce(TEvent @event, TModel? current, EventContext context)`. At most three parameters. |
| Current state | Declare it nullable. It is `null` for the first event and after removal. |
| Return | `TModel`, `TModel?`, `Task<TModel>` or `Task<TModel?>`. Bare `Task`, `ValueTask` and `Task<object>` are invalid on the self form. |
| Remove | Return `null`. |
| Ignore | Return `current`. |
| Dispatch | By the first parameter: exact event type, then nearest base class, then most-derived interface. An unresolvable tie fails registration with `AmbiguousSelfReducerMethod`; a `Reduce` method outside the allowed shape fails with `InvalidSelfReducerSignature`. One method per event type. |
| Dependencies | None. `Reduce` takes no services; if the fold needs one, it is not a reducer concern. |
| Host type | Concrete and non-generic. |
| Purity | Never mutate `current`; use `with`. No clock, I/O or static mutable state. Use `context.Occurred`, `context.CausedBy`, `context.SequenceNumber` and `context.EventSourceId` for recorded metadata. |

## Separate reducer class

Use `IReducerFor<TModel>` when the model is a shared contract that should not own the fold, or when instance replay notifications are needed. Method names are free; dispatch is by the first parameter. Exactly one instance method, public or non-public, is bound per event type: public wins over non-public, then more parameters, then ordinal name. An instance helper shaped like a reducer method (event first, read model second, optional `EventContext`, returning the model, its nullable form or a `Task` of it) competes too: it replaces the fold when it is public and the fold is not, when it has more parameters at the same accessibility, or when its name sorts first ordinally at equal accessibility and parameter count. Keep such helpers static or give them a different parameter shape.

```csharp
using Cratis.Chronicle.Reducers;

public class AccountBalanceReducer : IReducerFor<AccountBalance>
{
    public AccountBalance Deposited(AmountDeposited deposited, AccountBalance? current, EventContext context) =>
        (current ?? new(0, 0)) with { Balance = (current?.Balance ?? 0) + deposited.Amount };

    public AccountBalance? Closed(AccountClosed closed, AccountBalance? current) => null;
}
```

Same rules as above, except that methods are instance methods, the class may take constructor dependencies, and a method returning bare `Task` removes the instance. A model built by an `IReducerFor<T>` must not also declare static `Reduce` methods.

One read model per reducer class. A non-generic class that implements `IReducerFor<>` for two read models, including through a base class, fails default discovery with `TypeMustImplementOnlyOneReducer`; discovery skips generic classes. Analyzer CHR0057 reports the same shape at build time, inherited interfaces included. Split it into one reducer class per read model.

## Redacted events

When an event is redacted, a reducer class that handles its type can also handle `EventRedacted` (`Cratis.Chronicle.Events`) to sanitize the derived state, or return `null` to remove it:

```csharp
public AccountBalance? Redacted(EventRedacted redacted, AccountBalance? current, EventContext context) => null;
```

The marker reaches the reducer only for positions of event types it already handles. Redaction requests replay of replayable reducers, so the handler runs when the reducer reads that position.

## Id, event sequence and active flag

`[Reducer]` is optional; add it only for a non-default value. It goes on the read model (self form) or on the reducer class.

```csharp
[Reducer("account-balance")]                         // stable id; the default is the type's full name
[Reducer(eventSequence: "payments")]                 // observe another sequence; the default is the event log
[Reducer(isActive: false)]                           // registered but not maintained by the kernel
```

`[EventSequence("payments")]` and `[EventLog]` (`Cratis.Chronicle.EventSequences`) select the sequence as separate attributes. `isActive: false` only stops observation; it does not make reads on-demand.

For subscribed foreign events, `[EventStore("payments")]` on the reducer selects that store's inbox. Do not combine it with explicit sequence selection. With no selection, a common foreign store on the handled event types implies its inbox; the local store uses the event log. Do not mix origins requiring different inboxes.

Generation delivery is client-wide: set `options.EventGenerationDelivery = EventGenerationDelivery.Pinned` only to request the subscribed generation instead of default `Compatibility`. See `cratis-chronicle-evolve-event`. The client fingerprints reducer definitions automatically; no manual version string is needed.

## Passive read model

Put `[Passive]` (`Cratis.Chronicle.ReadModels`) on the read model, not on a reducer class. Chronicle then stores nothing and folds the event source's events when the instance is read by id, so the result includes the latest append.

```csharp
[Passive]
public record AccountBalance(decimal Balance, int RejectedWithdrawals) { /* Reduce methods */ }
```

For an ordinary typed read use `var balance = await eventStore.ReadModels.GetInstanceById<AccountBalance>("account-1");`. The same call reads a materialized reducer or folds a passive reducer on demand. Handle missing state.

Use it for state that is read rarely or must be current when read. It costs an event read per call and does not create a queryable collection. A passive read does not guard a later append: another writer can append between the read and the write. When the state gates a write, read it as a decision read (`cratis-chronicle-protect-decision`). Check `eventStore.GetDecisionReads().Admit<AccountBalance>()` first and act on `IsAdmitted` and `Reason`. Refusals include a reducer that observes another sequence than the event log, filters its events, is a separate reducer class with a constructor dependency other than `ILogger<T>`, handles more than one generation of an event type, or is asked for a single stream; the list is not exhaustive. On refusal, do not fall back to the unguarded read. Guard a history read only when the append targets the same sequence that read covered, because the concurrency check runs against the sequence being appended to. Otherwise use a constraint, and only one that actually expresses the invariant (`cratis-chronicle-constrain-append`). For explicit reconstruction:

```csharp
var reducers = eventStore.Reducers;
var balance = (AccountBalance?)await reducers.GetInstanceById(typeof(AccountBalance), new ReadModelKey("account-1"));
var balances = await reducers.GetInstances(typeof(AccountBalance), new EventCount(50));
```

The second call folds a prefix across **all** sources: order handled event types by sequence number, take the count, then apply observer filters and group by source. Omit the count for all history. It is not a per-key limit, timestamp or efficient sink query. Rejected events count toward the bound. `eventStore.ReadModels.GetSnapshotsById` returns no reducer history; use projection snapshots when you need a historical read surface.

`eventStore.ReadModels.Watch<T>()` gets kernel changes (`Added`, `Modified`, `Removed` with the causing event context) only for an active reducer with event types. For a passive, inactive or no-event-type reducer it sees only this client's local folds: every non-removal is `Modified`, never `Added`, with no causing event context and no changes made by other clients.

## Filters

```csharp
[FilterEventsByTag("retail")]
[FilterEventsByTag("priority")]          // repeatable: an event with any of the tags matches
[EventSourceType("account")]
[EventStreamType("ledger")]
public record AccountBalance(decimal Balance, int RejectedWithdrawals) { /* ... */ }
```

Tag, source type and stream type combine with AND. Filters apply to live delivery, catch-up, replay and recovery. `[Tag("finance")]` / `[Tags("finance", "reporting")]` on the reducer only label the observer; they do not filter. There is no filter on event stream id. `[FromEventSource<TSource>("ledger")]` replaces the two string attributes: `TSource` is an `IEventSource` definition type, and the reducer is filtered to that source's type and to the named stream declared on it. An unregistered source or a stream the source does not declare is rejected at registration.

## Batch method

Use when folding all of one event source's delivered events in one pass is cheaper. Decorate one method with `[Observes<TEvent>]` per event type (`Cratis.Chronicle.Observation`).

```csharp
public record AccountBalance(decimal Balance, int RejectedWithdrawals)
{
    [Observes<AmountDeposited>]
    [Observes<AmountWithdrawn>]
    public static AccountBalance? Reduce(EventBatch events, AccountBalance? current, BatchContext context) =>
        events.Aggregate(current ?? new AccountBalance(0, 0), (state, e) => e.Event switch
        {
            AmountDeposited deposited => state with { Balance = state.Balance + deposited.Amount },
            AmountWithdrawn withdrawn => state with { Balance = state.Balance - withdrawn.Amount },
            _ => state
        });
}
```

- Parameters: `EventBatch`, the nullable current state, then optionally `BatchContext`, `CancellationToken` and services resolved from the delivery scope. On the self form the method is static and named `Reduce`; on a reducer class the name is free.
- It is called once per event source of each delivered page and returns the next state, or `null` to remove.
- Exactly one batch method per reducer, and never together with per-event methods.
- For invalid input call `events.Fail(entry.Context, exception)`; for a temporary condition call `events.Defer(entry.Context, TimeSpan.FromSeconds(5))`, then return without publishing tentative state. Pass `entry.Context.EventSourceId` instead to mark the partition at its first entry. An absent partition throws; when delivery cannot defer (including a local fold), deferral is reported as failure.
- `context.Origin` distinguishes `Live`, `CatchUp`, `Replay`, `Retry` and `Unknown`; `context.IsReplay` is a convenience. `context.Partitions`, `EventCount`, `FirstSequenceNumber` and `LastSequenceNumber` describe the page, not just `events`. Use `context.Deadline` (nullable) and `context.CancellationToken` for delivery limits; the token is also cancelled when the client shuts down, so pass it to every awaited call. Also, `ObserverId`, `EventStore`, `Namespace` and `EventSequenceId` identify the subscription.

## Replay hooks

Self form: public static methods returning exactly `Task`, named `BeginReplay`, `EndReplay`, `BeginReplayPartition(Partition)` and `EndReplayPartition(Partition)`.

```csharp
public static Task BeginReplay() => Task.CompletedTask;
public static Task EndReplayPartition(Partition partition) => Task.CompletedTask;
```

Reducer class: implement `ICanBeNotifiedWhenReplay` (`BeginReplay` / `EndReplay`) and/or `ICanBeNotifiedWhenPartitionReplayed` (`BeginReplayPartition` / `EndReplayPartition`) from `Cratis.Chronicle.Observation`. Each notification runs on a new instance in its own scope, so do not keep state between a notification and a fold.

## Partition concurrency

Put `[BatchSize(MaxEvents = 80, MaxBytes = 262144, MaxConcurrency = 2)]` on the reducer type to bound events, UTF-8 JSON content bytes and simultaneous source folds per page. Zero uses defaults: 100 events for per-event methods or 500 for batch, kernel byte maximum, processor count for page concurrency. The kernel caps `MaxEvents` at `observers.maxEventsPerPage` (default 1000) and `MaxBytes` at `observers.maxBytesPerSubscriberCall` (default 4 MiB; the read-model states in the page count toward it). During catch-up, replay and retry the kernel hands over at most `observers.maxEventsPerSubscriberCall` events per call (default 100), so a declared bound above that takes effect there only once the operator raises it. Live pages are likewise bounded by `observers.liveDeliveryBudget` (default 100); larger live batches go to catch-up. All three are kernel `observers` settings, not client code. `MaxDelayMilliseconds = 25` requests a live fill delay but is not enforced; live pages contain what is waiting. Negative values are invalid.

Separately, `options.Reducers.MaxConcurrentPartitions = 4` on `ChronicleOptions` bounds how many event sources fold at once. The default is the processor count, capped at 8; values below 1 are refused.

## Discovery, registration and ownership

- Default discovery finds `IReducerFor<T>` classes and models with valid static `Reduce` methods.
- With discovery turned off, nominate the type through `ExplicitArtifacts.RegisterReducer<T>()` (optionally with an id); a self-reducing model is nominated the same way. See `cratis-chronicle-connect-application`.
- `eventStore.Reducers.Register<TReducer, TReadModel>()` registers a reducer class at runtime.
- For explicit runtime registration use `await eventStore.Reducers.Register<AccountBalance>()` for the self form, or `Register(typeof(AccountBalance))`. Hosts managing the discovery lifecycle can `await reducers.Discover()` then `await reducers.Register()`.
- Give a model one builder. Registration enforces this only where a self-reducing model is involved: giving it a second builder (a reducer class, a projection, or projection attributes on the model itself) throws `AmbiguousReadModelBuilder`, naming every conflicting builder: keep one and delete the rest. An `IReducerFor<T>` class and a projection for the same model are not caught by this check, so do not rely on it to find that pair.

## Operate

`eventStore.Reducers` (`IReducers`):

| Call | Purpose |
| --- | --- |
| `GetStateFor<TReducer>()` | Running state and position. |
| `GetFailedPartitionsFor<TReducer>()` | Failed event sources with attempts. |
| `Replay<TReducer>()` / `Replay(ReducerId)` | Rebuild from the start; returns a `JobId`. |
| `FastForward<TReducer>()` | Move to the tail, skipping unhandled events; returns `FastForwardResult`. |
| `GetHandlerFor<TReducer>()` / `GetHandlerById(id)` | The registered handler and its definition. |

For self models use `reducers.GetHandlerFor(typeof(AccountBalance))` or `GetHandlerForReadModelType(typeof(AccountBalance))`. `GetAllHandlers()` enumerates local handlers, `HasFor<AccountBalance>()`, `HasFor(typeof(AccountBalance))` and `HasReducerFor(typeof(AccountBalance))` test model coverage, and `GetClrType(id)` maps a reducer ID to its type. Type overloads of `GetStateFor`, `GetFailedPartitionsFor` and `Replay` accept the reducer type (the model for self form). Use `FastForward(id)` for a self reducer. Inspect the replay job for completion; fast-forward skips history without repairing state.

```csharp
var handler = reducers.GetHandlerForReadModelType(typeof(AccountBalance));
await handler.WaitTillReachesEventSequenceNumber(appendedSequenceNumber);
```

Extension helpers on the handler/collection: `WaitForState` (handler `WaitForStateAndGetState` also returns the state), `WaitTillActive`, `WaitTillSubscribed`, `WaitTillReachesEventSequenceNumber`, `WaitForThereToBeFailedPartitions`; use them in specifications and startup probes, not on request paths. On the handler `WaitTillActiveAndGetState` also returns state. Recovery needs operator approval: see `cratis-chronicle-inspect-observer`.

## Specifications

Call the fold directly first; it is a pure function. Cover: first event with `null` current, accumulation, every branch, the ignored event, removal, and re-creation after removal.

For wiring (dispatch, keys, discovery) use one `ReadModelScenario<TModel>` from `Cratis.Chronicle.Testing.ReadModels`:

```csharp
var scenario = new ReadModelScenario<AccountBalance>();
await scenario.Given
    .ForEventSource("account-1")
    .Events(new AmountDeposited(100), new AmountWithdrawn(30));

scenario.Instance!.Balance.ShouldEqual(70m);
```

The rest of the scenario API is taught by `cratis-specifications-exercise-backend`.

## Analyzer diagnostics

| Id | Meaning |
| --- | --- |
| CHR0006 | A reducer method's signature is not one of the allowed forms. |
| CHR0007 | The event parameter's type lacks `[EventType]`. |
| CHR0051 | The current-state parameter is not declared nullable. |
| CHR0057 | One class implements more than one closed `IReducerFor<>`/`IProjectionFor<>` interface; declare one artifact per class. |
| CHR0065 | A fold method on a self-reducing model will not be discovered because of its name or because it is an instance method. |

Fix the code; do not suppress these.

## Not supported in this SDK

- No single-partition retry on `IReducers` or `IFailedPartitions`: inspect failed partitions, correct the cause, then request a targeted retry through Workbench or the CLI.
- No reducer join, custom grouping key or stream-ID admission filter: use a projection for joins/re-keying; for a domain-specific no-op, return current state.
- No explicit reducer version or per-reducer generation-delivery switch: rely on the definition fingerprint and configure generation delivery on the client.
