<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-events.md -->
# Prove a C# append contract with EventScenario

## Contents

- Append and assert
- Members
- Append-result assertions
- Event-sequence assertions
- Close and reopen a scope
- Redact events
- Control time and artifacts

Names are illustrative; the application's own domain language replaces them.

## Append and assert

`EventScenario` (namespace `Cratis.Chronicle.Testing.EventSequences`) checks what the event log accepts: constraints, concurrency and the resulting sequence. Seed the competing fact in `Given`, append through `When`, and keep the returned `AppendResult`. A completed task does not mean the append was accepted.

```csharp
using var scenario = new EventScenario();
await scenario.Given.ForEventSource(existing).Events(new CarrierRegistered("Aster"));

var result = await scenario.When.ForEventSource(other).Events(new CarrierRegistered("Aster"));

result.ShouldHaveConstraintViolation("UniqueCarrierName");
```

- Assert the specific channel: `ShouldHaveConstraintViolation(name)`, `ShouldHaveConcurrencyViolations()` or `ShouldHaveErrors()`. `ShouldBeFailed()` alone accepts any of them.
- A refused append has no position: `result.SequenceNumber` is `EventSequenceNumber.Unavailable`. Assert the refusal channel, never a sequence number, for a refusal.
- `When...Events(a, b)` appends one event at a time and stops at the first rejection. It **does not roll back the events already accepted**. To prove an atomic batch, call `AppendMany` on `scenario.EventLog` and assert its result.
- Assertions on `scenario.EventLog`, such as `ShouldHaveTailSequenceNumber(...)` and `ShouldHaveAppendedEvent<T>(...)`, return `Task`. Await them.

## Members

| Member | Use |
| --- | --- |
| `new EventScenario()` | Event log of an isolated in-memory store with the application's discovered artifacts and constraints |
| `new EventScenario(constraintProvider)` | Supply constraints explicitly through an `ICanProvideConstraints` |
| `new EventScenario(defaults)` | Share explicit artifacts, services or a clock through a `Defaults` instance. Constraints are discovered from those defaults, not from the shared artifacts |
| `new EventScenario(defaults, constraintProvider)` | The same, with constraints from the given `ICanProvideConstraints`. See the note on `null` below the table |
| `new EventScenario(eventSequenceId, eventStoreName, namespaceName)` | Target another event sequence, store name or namespace; overloads add `defaults` first or a constraint provider last |
| `Given.ForEventSource(id).Events(...)` | Seed history; awaited. A seeded event the log refuses throws `GivenEventAppendFailed` naming the violations, so a spec never runs against history it did not receive |
| `When.ForEventSource(id).Events(first, ...)` | The act; returns `AppendResult` |
| `EventLog` / `EventSequence` | The real client API over the in-memory store, for `Append`, `AppendMany`, `HasEventsFor` and the assertions below |
| `ReadModels` | Read models folded from this scenario's own log: `GetInstanceById`, `GetInstances` and `Observe<T>()`. See the note below the table |
| `Time` | The scenario clock, a `ScenarioTime` |
| `Dispose()` | Release the scenario; use `using` or `Destroy` |

For event types or constraints that exist only for one run, such as generated ones, the default is `new EventScenario(new Defaults(runArtifacts))`: that run's `IClientArtifactsProvider` then drives event-type discovery, serialization and constraint discovery. Do not add per-run artifacts to the shared provider behind `Defaults.Instance`. What `null` means for the constraint provider depends on the overload:

| Overload | `null` constraint provider |
| --- | --- |
| `(defaults, constraintProvider)` | Still discovers constraints from `defaults`. To run without constraints, pass a provider whose `Provide()` returns an empty list |
| `(constraintProvider)` and `(eventSequenceId, eventStoreName, namespaceName, constraintProvider)` | No constraints. These use the shared artifacts |

`scenario.ReadModels` is the surface to hand to code that depends on `IReadModels` and enumerates or observes. It reads only what was seeded or appended through this scenario (`Given`, `When`, `EventLog`).

- `await scenario.ReadModels.GetInstances<T>()` returns the collection folded from the log, and `GetInstanceById<T>(key)` one instance.
- `scenario.ReadModels.Observe<T>()` (import `System.Reactive.Linq` to subscribe) emits the collection on subscription and again after each successful append that changes it; an unchanged collection does not emit. Await a signal completed by the subscription, for example a `TaskCompletionSource` per expected emission, with a timeout. Never sleep before asserting. Dispose the subscription. Passive read models and event-target projections cannot be observed.
- To give an existing testing read-model surface this behaviour over a log you already hold, wrap it: `new ReadModelsForTesting(inner, eventLog)` (namespace `Cratis.Chronicle.Testing.ReadModels`). Take `inner` from the testing event store that owns that log, so its artifacts, explicit projections and services are kept.

This proves the fold and what the subscriber is handed. It does not prove kernel delivery or a sink's change notifications.

## Append-result assertions

| Assertion | Passes when |
| --- | --- |
| `ShouldBeSuccessful()` / `ShouldBeFailed()` | The append succeeded / failed for any reason |
| `ShouldHaveConstraintViolations()` / `ShouldNotHaveConstraintViolations()` | Any / no constraint was violated |
| `ShouldHaveConstraintViolationFor(name)` | That named constraint was violated (`ShouldHaveConstraintViolation(name)` is the same check) |
| `ShouldHaveConcurrencyViolations()` / `ShouldNotHaveConcurrencyViolations()` | A / no concurrency scope conflicted |
| `ShouldHaveErrors()` / `ShouldNotHaveErrors()` | The result carries / lacks errors |

## Event-sequence assertions

All return `Task`; await them. An unawaited one is compile error `CHR0039`.

| Assertion on `scenario.EventLog` | Passes when |
| --- | --- |
| `ShouldHaveTailSequenceNumber(expected)` | The last sequence number equals `expected`; numbering starts at 0 |
| `ShouldHaveAppendedEvent<TEvent>()` | Some event of that type exists |
| `ShouldHaveAppendedEvent<TEvent>(eventSourceId)` | One exists for that source |
| `ShouldHaveAppendedEvent<TEvent>(sequenceNumber)` | The event at that position is a `TEvent` |
| Each of the three with a trailing `Action<TEvent>` or `Func<TEvent, bool>` | The found event also passes the validator's assertions or the predicate |
| `ShouldHaveAppendedEvent<TEvent>(sequenceNumber, eventSourceId, validatorOrPredicate)` | Position, source and content all match |

Prefer the source-scoped forms: an event on the wrong source is the defect a type-only check hides.

## Close and reopen a scope

`EventScenario` runs the kernel's closed-stream check. Event types declared with `[ClosesStream]` are discovered like other constraints; for declaring closures see `cratis-chronicle-constrain-append`.

```csharp
[EventType, ClosesStream(
    Dimensions = ClosedStreamDimensions.EventSourceId | ClosedStreamDimensions.EventStreamId,
    EventStreamIdFrom = nameof(Period),
    ReopenedBy = [typeof(PeriodReopened)])]
public record PeriodClosed(string Period);
[EventType] public record PeriodReopened(string Period);
[EventType] public record EntryPosted(string Description);

using var scenario = new EventScenario();
(await scenario.EventLog.Append("ledger-1", new PeriodClosed("2026-04"))).ShouldBeSuccessful();

var covered = await scenario.EventLog.Append("ledger-1", new EntryPosted("late"), "ledger", "2026-04");
var otherSource = await scenario.EventLog.Append("ledger-2", new EntryPosted("open"), "ledger", "2026-04");
var nextPeriod = await scenario.EventLog.Append("ledger-1", new EntryPosted("next"), "ledger", "2026-05");

covered.ShouldHaveConstraintViolation("closed-stream");
otherSource.ShouldBeSuccessful();
nextPeriod.ShouldBeSuccessful();
```

- Without `Dimensions`, the closing event's own stream type is part of the scope, and an append without a stream type uses `All`. Either declare dimensions without `EventStreamType` (as above), or append the closing, reopening and covered events on the same stream type. Otherwise the covered append is not covered and a reopen spec passes vacuously.
- A refusal into a closed scope is always the violation named `closed-stream`, whatever `Name` the declaration has. That `Name` is the closure owner, reported as `ClosedBy` by `await scenario.EventSequence.GetClosedStreams()` (null for a manual closure).
- Prove the scope, not only the refusal: an append that differs in one closed dimension is still accepted.
- To prove reopening, seed the closing event with `Given`, append the reopening event (same stream-id property) and assert it succeeded, then assert that a covered append succeeds.
- In one `AppendMany`, order counts: close then covered fails the whole batch; close, reopen, covered succeeds.
- A reopening event lifts only its own declaration's closure. A manual `EventSequence.CompleteStream(scope)` on the same scope still refuses it with `closed-stream`.

## Redact events

`await scenario.EventSequence.Redact(sequenceNumber, reason)` and `await scenario.EventSequence.Redact(eventSourceId, reason, typeof(SomeEvent))` run synchronously inside the scenario. Assert right after the call, with no wait or polling, and use the scenario rather than a substituted `IEventLog` that only checks call arguments.

```csharp
[EventType] public record NoteWritten(string Text);

using var scenario = new EventScenario();
var memberId = EventSourceId.New();
var note = await scenario.EventLog.Append(memberId, new NoteWritten("Call me at 555-0100"));
var kept = await scenario.EventLog.Append(memberId, new NoteWritten("keep"));

await scenario.EventSequence.Redact(note.SequenceNumber, "Subject asked for erasure");

var events = await scenario.EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
events.Count.ShouldEqual(2);
var redacted = events.Single(_ => _.Context.SequenceNumber == note.SequenceNumber);
redacted.Context.EventType.Id.Value.ShouldEqual("EventRedacted");
redacted.Context.EventSourceId.ShouldEqual(memberId);
var other = events.Single(_ => _.Context.SequenceNumber == kept.SequenceNumber);
((NoteWritten)other.Content).Text.ShouldEqual("keep");
```

- Each targeted event keeps its sequence number and event source; its event type becomes `EventRedacted`. The stored marker keeps the reason and the original event type. Untargeted events keep their type and content; assert that too.
- The event-source form redacts only the listed event types; with none, every event of that source. Redaction works on the event log and on a named sequence (`new EventScenario(eventSequenceId, eventStoreName, namespaceName)`). `EventSequenceNumber` is in `Cratis.Chronicle.Events`.
- Only the two redaction requests are served. `Revise` and other operations that run through the System sequence throw with a message containing "not available in test scenarios".
- The scenario hosts no observers, so nothing is replayed after a redaction. Prove a revision, or how a projection, reducer or reactor reacts to a redaction, against a running kernel; see the revise and redact helpers in [csharp-integration.md](csharp-integration.md#fixture-and-context-members).

## Control time and artifacts

- `scenario.Time.Advance(duration)` and `scenario.Time.AdvanceTo(instant)` move the scenario clock forward; `Now` reads it. It starts at 2026-01-01T00:00:00Z, never moves backward (a negative duration or an earlier instant throws `ScenarioTimeCannotMoveBackwards`), and supplies the default occurrence time of appended events and the timestamps of effect receipts. Advancing it never delivers work or fires timers.
- `new Defaults(artifacts, serviceProvider, options, time)` builds explicit defaults: `artifacts` is an `IClientArtifactsProvider`, for which `InMemoryClientArtifactsProvider` lets a spec list exactly the `EventTypes`, `Projections`, `ModelBoundProjections`, `Reducers`, `Reactors`, `UniqueConstraints` and other artifact types in play. Use it when discovery over the loaded assemblies picks up artifacts the spec must not see, or when several scenarios share one clock. `Defaults.Instance` is the discovered default. A scenario that needs the schema of an event type or generation missing from those artifacts fails with `EventSchemaNotDiscovered`; add that type and generation to the provider.
- When the code under test checks the store name or namespace, give the test store that identity: `new Defaults(artifacts, serviceProvider, options, time, eventStoreName, namespaceName)` with an `EventStoreName` and an `EventStoreNamespaceName` (`time` may be `null`). Pass those defaults to `ReactorScenario`, `ReadModelScenario` or `OccurrenceScenario`, and the store each scenario creates takes that store name and namespace. Other `Defaults` give store `testing` in namespace `default`. Limits:
  - A `ReactorScenario` given an explicit `eventStore` uses that store's identity instead. `EventStoreForTesting` takes names only in its full constructor `(serviceProvider, artifacts, options, time, eventStoreName, namespaceName)`, where `time` is a non-null `ScenarioTime`; no constructor takes the names alone. Prefer the `Defaults` above.
  - Redelivered occurrences and events passed to `ProcessAppendedEvents` keep the store name and namespace of their original contexts.
  - An occurrence handler receives the namespace in `OccurrenceContext.Namespace`, but no store name.
  - `EventScenario` never takes its identity from `Defaults` (without explicit names it uses `test-event-store` in `default`): pass the names with `new EventScenario(defaults, eventSequenceId, eventStoreName, namespaceName)`.
  - Matching names alone never share storage: each store a scenario creates is private. To share events, share one store explicitly; see [csharp-read-models.md](csharp-read-models.md#share-or-isolate-the-in-memory-store).
- `RoundDownTicks()` on `DateTimeOffset`, `DateTime` and `TimeOnly` trims a value to the precision a stored event keeps, so an expected timestamp compares equal after a round trip.
