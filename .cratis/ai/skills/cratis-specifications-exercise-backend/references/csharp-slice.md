<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-slice.md -->
# C# slices, decisions and validators

Names are illustrative; the application's own domain language replaces them.

## Slice

`Slice<TCommand>` (package `Cratis.Arc.Chronicle.Testing`, namespace `Cratis.Arc.Chronicle.Testing.Slices`) wraps a command scenario in one given/run/then shape for an event-sourced command. Choose it when the spec reads as "given these events, when this command, then these events or this refusal". Use `CommandScenario<TCommand>` directly when the spec needs claims shortcuts, pinned generated values, a fixed clock, a tenant, `Validate`, or operation assertions; `slice.Scenario` exposes the underlying scenario for an occasional one.

```csharp
public class when_releasing_a_held_parcel : Specification
{
    readonly ParcelId _parcel = ParcelId.New();
    Slice<ReleaseParcel> _slice;

    async Task Establish()
    {
        _slice = new Slice<ReleaseParcel>(new ReleaseParcel(_parcel))
            .GivenEvents(new ParcelHeld("depot-4"));
        await _slice.Run();
    }

    [Fact] void should_succeed() => _slice.Then.ShouldBeSuccessful();
    [Fact] Task should_release_it() => _slice.Then.ShouldHaveAppendedEvent<ParcelReleased>(_parcel);

    async Task Destroy() => await _slice.DisposeAsync();
}
```

`Run` is the act; it may equally be the body of `Because`.

| Member | Use |
| --- | --- |
| `new Slice<TCommand>(command)` | The command under specification; `Command` returns it |
| `GivenEvents(events)` | Seed history on the command's own event source |
| `GivenEvents(eventSourceId, events)` | Seed history on another source |
| `GivenReadModel<T>(readModel)` / `GivenReadModel<T>(eventSourceId, readModel)` | Pin the read model instance the command receives |
| `GivenCaller(principal)` | Run as that `ClaimsPrincipal` |
| `await Run()` | Execute once; returns the outcome. A second call throws `SliceAlreadyRun` |
| `Then` | The outcome; throws `SliceNotRun` before `Run()` |
| `Then.Result` | The `CommandResult`, for the full assertion set under Command result assertions |
| `Then.Scenario` / `slice.Scenario` | The underlying `CommandScenario<TCommand>` |

| Assertion on `Then` | Passes when |
| --- | --- |
| `ShouldBeSuccessful()` | The command succeeded |
| `ShouldBeRejected()` / `ShouldBeRejected(reason)` | Validation rejected it / with exactly that message |
| `ShouldBeDenied()` | The caller was not authorized |
| `await ShouldHaveAppendedEvent<TEvent>(eventSourceId)` / `(eventSourceId, e => ...)` | That event was appended to that source |
| `await ShouldHaveAppendedEventsInOrder(...)` / `ShouldHaveAppendedEventsInAnyOrder(...)` | Exactly these events were appended |
| `await ShouldNotHaveAppendedEvents()` / `(eventSourceId)` | Nothing was appended, anywhere or to that source |

For a refusal assert the reason and that nothing was appended. The implicit event source of `GivenEvents(events)` requires the command to identify its event source.

## Decision and validator checks without the pipeline

These check one piece in isolation; they never execute the pipeline, prove an append or consult assertion policies. Keep a scenario or slice for what the command commits. Each returns the matched value for further checks.

| Assertion | Passes when |
| --- | --- |
| `decision.ShouldBeEvent<TEvent>([predicate])` | The value `Handle()` returned is exactly that event type; the receiver may be an event, a `Result`, a tuple or a collection |
| `decision.ShouldBeEventAssignableTo<TEvent>([predicate])` | The same, accepting a derived type |
| `decision.ShouldContainEvent<TEvent>([predicate])` / `ShouldContainEventAssignableTo<TEvent>([predicate])` | The returned collection contains a matching event |
| `routed.ShouldTarget(eventSourceId)` | An `EventForEventSourceId` decision targets that source; `ShouldBeEvent<TEvent>` then checks its event |
| `routedEvents.ShouldContainEvent<TEvent>([eventSourceId,] [predicate])` | A collection of `EventForEventSourceId` holds a matching event, optionally for that source |
| `result.ShouldBeAccepted()` | A `Result<T, ValidationResult>` holds the value; returns it |
| `result.ShouldBeRejected([reason])` / `result.ShouldHaveValidationErrorBecauseOf(reason)` | It holds a `ValidationResult`, with exactly that message / that `ValidationResultReason` |
| `validator.ShouldAccept(command)` / `await ShouldAcceptAsync(command)` | A command validator accepts the command |
| `validator.ShouldReject(command, because)` / `await ShouldRejectAsync(command, because)` | It rejects it with exactly that message; use the async form when the validator has asynchronous rules |
