<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/csharp-outputs.md -->
# Return facts or request a decision

Return `void` or a completed `Task` for no append. Return a registered event (or `Task<TEvent>`) to append to the triggering source by default. Return an `EventForEventSourceId` to choose another history. Return an ordered enumerable, possibly mixing bare and targeted events, for one append rather than making separate writes:

```csharp
[OnceOnly]
public IEnumerable<object> Dispatched(ParcelDispatched fact) =>
    [new TransitStarted(fact.TrackingNumber),
     new EventForEventSourceId(fact.DepotId, new DepartureLogged(fact.TrackingNumber))
     { EventStreamId = "departures", Tags = ["outbound"] }];
```

For bare results implement on the reactor `ICanProvideEventSourceId`, `ICanProvideSubject` or `ICanProvideEventStreamId` with `GetEventSourceId()`, `GetSubject()` or `GetEventStreamId()` respectively; use reactor `[EventStreamId]`, `[EventStreamType]`, `[EventSourceType]` metadata where appropriate. An explicit wrapper takes precedence; set its `Subject`, `EventSourceType`, `EventStreamType`, `EventStreamId` and tags deliberately. Keep order stable: Chronicle derives automatic append keys by delivery and output position. `[Reactor("dispatch-log", effectEpoch: 1)]` (also available with an event sequence) deliberately changes automatic output identity (and named keys from `IdempotencyKeyFor`, but not `delivery.Id`); inspect `delivery.EffectEpoch`. Do not bump it to retry a failed delivery.

The derived keys are what stop a repeated delivery from appending a returned event again, and they need a kernel that supports idempotent appends. A kernel without that support appends returned events **without** derived keys and the client logs one warning per reactor, so a redelivery can append a copy: upgrade the kernel; do not replace returned events with manual appends. An `IdempotencyKey` you set yourself on an `EventForEventSourceId` is kept and never silently dropped: on such a kernel the return fails with `IdempotentAppendsNotSupported` and nothing is appended. `ReactorEffectKeysNotEstablished` means the client does not yet know what the kernel supports: nothing was appended, the client keeps asking, and a later retry can succeed. If the retries run out first, restore the connection before clearing the quarantine. Do not toggle `skipCompatibilityCheck` while deliveries are pending, because a retry can then append the same event twice.

When several outputs depend on independently observed state, return `EventsWithConcurrencyScopes` with the ordered targeted events and the observed concurrency conditions. For example, given `depotOutput`, `parcelOutput` and scopes obtained at decision time:

```csharp
return new EventsWithConcurrencyScopes([depotOutput, parcelOutput],
    [new(depotOutput.EventSourceId, depotScope), new(parcelOutput.EventSourceId, parcelScope)]);
```

All guards must pass together. Missing scope or `ConcurrencyScope.NotSet` permits strategy resolution; `ConcurrencyScope.None` explicitly disables the check. Keep repeated labels as ordered pairs (`Entries`), not a dictionary: the `ConcurrencyScopes` dictionary view rejects repeated labels.

For a custom result, implement `IReactorSideEffectHandler` in `Cratis.Chronicle.Reactors.SideEffects`. Claim only your contract (`CanHandleReturnType(Type t) => t == typeof(CarrierRequest)` for synchronous dispatch); `CanHandle(ReactorContext, object)` selects values, with an additional store-aware overload. `Handle(ReactorContext, IEventStore, object)` returns `Task<Result<ReactorSideEffectFailure>>`; report failure rather than silently completing. Register the handler with DI. `[ReactorSideEffect]` on a return type informs the analyzer, not runtime registration. For a custom collection claim the collection itself.

With the Arc Chronicle integration return a `CommandInvocation` when the next action must make its own decision:

```csharp
public CommandInvocation Dispatched(ParcelDispatched fact) =>
    Invoke.Command(new ReserveLoadingBay(fact.DepotId))
        .OnRefused(Refused.ByConstraint("AvailableBay"), r => new BayUnavailable(fact.DepotId))
        .Acknowledge(Refused.ByAuthorization);
```

Use `Cratis.Arc.Chronicle.Reactors`. Match the exact constraint name. Selectors include `ByValidation`, `ByConstraint(name)`, `ByAnyConstraint`, `ByAuthorization` and `Any` (validation and constraints, not authorization). First match wins. A handled refusal stops later commands; earlier appends remain committed. Only acknowledge when no outcome fact is required. Concurrency and infrastructure failures aren't refusals. Preserve the actor for consequential commands.

The integration also executes a bare returned command (e.g. `public ReserveLoadingBay Dispatched(ParcelDispatched fact) => new(fact.DepotId);`), an enumerable of commands and/or invocations in order, and an enumerable mixing registered events with commands: all events are appended first as one batch, then the commands run in order; interleaving them in the collection does not interleave execution. If the append fails, no command runs. Without a matching refusal branch an unsuccessful command fails the delivery and stops later commands. Nothing spans the two groups: the event batch and the commands that already succeeded stay committed, and recovery redelivers the triggering event and runs the returned commands again from the first one, including those that already succeeded, stopping again at the first unsuccessful command. `[OnceOnly]` does not prevent that, so keep each returned command safe to repeat. To run a reactor's returned commands as the system with declared roles, see `[ExecuteCommandsAsSystem]` in `cratis-arc-authorize-request` (where installed). That attribute covers **returned** commands only. Prefer returning the command: a handler that calls `ICommandPipeline.Execute` itself runs with no principal unless it opens its own system scope, and must state what replay does (`ARCCHR0006`): `[OnceOnly]` when skipping the handler on replay is right, otherwise a `[Replay]` handler for the same event type.

A returned value that no side-effect handler claims (for example a custom type without a registered `IReactorSideEffectHandler`) fails the delivery with `UnhandledReactorReturnValue`. Return a supported type or register the handler.
