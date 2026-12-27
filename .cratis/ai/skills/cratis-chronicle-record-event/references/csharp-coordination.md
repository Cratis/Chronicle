<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/csharp-coordination.md -->
# Coordinate C# writes

## Contents

- Scope causation, correlation and authorship around a direct append
- Classify or enrich
- Build, retry or verify
- Stage and complete
- Observe the outcome

## Scope causation, correlation and authorship around a direct append

In a configured ASP.NET Core host inject `ICausationManager` (`Cratis.Chronicle.Auditing`). The ordinary append uses its ambient chain; dispose the scope to restore the previous chain.

```csharp
using (causationManager.BeginScope("packing", new System.Collections.Generic.Dictionary<string, string> { ["step"] = "confirm" }))
{
    var result = await eventLog.Append(shipmentId, new ShipmentPacked(3));
    if (!result.IsSuccess) return;
}
```

**Correlation.** An append without `correlationId:` takes the ambient correlation ID, which flows with the async execution context of the request or job. It does not cross a queue message, another process, or a thread started without that context: carry the value in the message and pass it as `correlationId:` on the append. To set the ambient value at a custom entry point, inject `ICorrelationIdModifier` (`Cratis.Execution`) and call `Modify(correlationId)` before the first append.

**Authorship.** Who caused an event is derived from the caller, not chosen by it. When the connection is authenticated as a signed-in Chronicle user, the kernel records that user as `CausedBy` for append, batch append, keyed append, revision and redaction, and ignores a supplied identity together with its on-behalf-of chain. An application connecting with client credentials may supply the end user and an on-behalf-of chain, and the kernel records the application itself only when the append carries no identity at all. The .NET client always sends one: its identity provider's current identity. Which identity that is depends on the provider. The base provider (`BaseIdentityProvider`) returns what `SetCurrentIdentity` set and `Identity.System` when nothing was set: outside a web request, set the end user on it before appending, otherwise the event is recorded as caused by the system identity, not by the application. The ASP.NET Core provider reads the request's `sub`, `name` and `preferred_username` claims instead, returns `Identity.NotSet` when all of them are missing, and does not use an identity set on it for an ordinary request: authenticate the request so the claims are present. Never rely on a supplied identity to attribute a write made under a user's own sign-in.

## Classify or enrich

```csharp
[EventType, Tag("dispatch", "audit")] // TagsAttribute is equivalent
public record ParcelAssigned([property: Audience] string Region);

using var scope = EventTags.Scope("channel", "counter");
var result = await eventLog.AppendWithNamedTags(parcelId, assigned,
    [new NamedTag("service", "express")], tags: ["priority"]);
```

Named tags are additive exact pairs, not replacements for plain `tags`. They need a kernel that supports them: an older kernel rejects the call with an `RpcException` whose status code is `Unimplemented` (a keyed append throws `IdempotentAppendsNotSupported` instead), and never drops the tags silently, so upgrade the kernel before the first named-tag append. Appends without named tags are unaffected. With SQL storage the table name `__cratis_named_tags` is reserved in each namespace database; the table Chronicle creates there is expected, but a conflicting table of that name that is not Chronicle's is detected when an event sequence is first migrated, and event-sequence operations in the namespace then fail with `NamedTagsTableCollision` until it is renamed. Use `AppendManyWithNamedTags` for a common batch label or `EventForEventSourceId.NamedTags` / `Tags` per entry. `[Audience]` has two roles. On the event type it makes an audience mandatory: appending that type without an `audience` tag, by any path (`Append`, `AppendMany`, outbox, unit of work), throws `MissingAudience` (`Cratis.Chronicle`); in a unit of work it throws when the event is added, not at commit. On a member (`[property: Audience]`) it only supplies the value from the payload and does not make an audience required. Use both when every event of the type must carry the value it holds. `using var audience = EventTags.Audience(region);` supplies the audience for appends inside the scope. Do not use audience selection as authorization.

Chronicle resolves each event's named tags in one step used by every append path (`Append`, `AppendMany`, unit-of-work staging), in this order: named tags already on the event (including call-site named tags), the ambient `EventTags.Scope` and an `[Audience]` property, then your `IEventTagEnricher`s; merged without duplicate name/value pairs. An ambient audience (`EventTags.Audience`, which is an `EventTags.Scope` for the audience tag) is stamped only on outbox appends and `[Audience]` types; other ambient pairs reach every event. Static `[Tag]` strings are plain tags: they are joined with call-site plain `tags` and de-duplicated separately, and enrichers neither see nor produce them. In a unit of work tags resolve when the event is added, not at commit. Enrichers are discovered automatically, resolved through dependency injection, all run for every event, and must be pure, synchronous and additive: they add tags and never remove or change existing ones. `EventTags.Scope(name, value)` flows with the async execution context until disposed, and nested scopes add up; open it with `using` where a request or background job starts. To change serialized content instead, provide additional event information:

```csharp
public class WriterTags : IEventTagEnricher
{
    public IEnumerable<NamedTag> GetTags(EventTagContext context) => [new NamedTag("writer", "dispatch")];
}
public class WriterInformation : ICanProvideAdditionalEventInformation
{
    public Task ProvideFor(System.Text.Json.Nodes.JsonObject payload)
    {
        payload["originSystem"] = "dispatch";
        return Task.CompletedTask;
    }
}
```

## Build, retry or verify

```csharp
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.EventSequences.Operations;

var cause = new Causation(System.DateTimeOffset.UtcNow, "packing",
    new System.Collections.Generic.Dictionary<string, string> { ["step"] = "confirm" });
var operations = eventLog.ForEventSourceId(parcelId, source => source.Append(assigned))
    .ForEventSourceId(depotId, source => source.WithConcurrencyScope(depotScope).Append(spaceReleased))
    .WithCausation(cause);
var entries = operations.GetEventsToAppend(); // GetAppendedEvents() for payloads only
var batch = await operations.Perform();      // Clear() instead to discard pending membership
```

For a replayable operation, persist a nonempty `IdempotencyKey` (up to 512 characters). If `SupportsIdempotentAppends` is false, don't downgrade silently. On retry reuse the same route, key and content; for `AppendManyOnce(source, events, key)` preserve order because keys derive from indexes. Mixed-source `AppendMany` takes `IdempotencyKey` on each entry; unkeyed entries are not deduplicated. `AppendOnceWithNamedTags` and `AppendManyOnceWithNamedTags` take the tags after the key.

```csharp
var once = await eventLog.AppendOnce(parcelId, assigned, new IdempotencyKey(operationId));
if (once.HasIdempotencyConflicts || !once.IsSuccess) return; // each IdempotencyConflicts entry has Key, ExistingSequenceNumber, StoredEventType, RequestedGeneration and Reason (Content, Generation, Unverifiable): surface them, do not acknowledge or re-key
var outcome = once.Outcome; // Appended, AlreadyAppended, AlreadyAppendedAfterErasure
```

A content, generation or unverifiable conflict is not a successful replay. Do not mint a replacement key. One keyed refusal is transient by design: an entry in `Errors` whose text starts with `IdempotencyKeyUnsettled` means another append with the same key was still in progress, or the key protecting its values changed during the append. Nothing was written and `IsRetryable` stays false, so detect it by that prefix and retry a bounded number of times with the same key, route and content; surface it if it persists. To serialize once, `var snapshot = await eventLog.Prepare(assigned);` then `await eventLog.AppendPrepared(parcelId, snapshot)` on the same sequence, or `AppendPreparedThroughEventSource(typeof(Shipment), shipmentId, snapshot, eventStream: "Packing")`. `await eventLog.VerifyContent(position, snapshot, parcelId)` yields `Equal`, `Different` or `Unavailable`; do not turn unavailable evidence into permission to retry.

## Stage and complete

```csharp
using var unit = store.UnitOfWorkManager.Begin(CorrelationId.New());
await eventLog.Transactional.Append(parcelId, assigned);
await eventLog.Transactional.AppendMany(depotId, depotEvents);
await unit.Commit(); // or await unit.Rollback() before completion
if (!unit.IsSuccess) return; // inspect GetConstraintViolations(), GetConcurrencyViolations(), GetAppendErrors()
```

Staging is not storage. `Transactional.AppendWithNamedTags` and `AppendManyWithNamedTags` retain batch labels. Ordinary `eventLog.Append` is not rolled back. Do not start or commit a second unit when the host owns one.

- **Boundary:** a unit belongs to the event store and namespace it was begun on, and `Commit()` sends everything staged as one atomic append to one event sequence. Stage through a single sequence per unit; once an ordered batch (below) or a decision read takes part, staging for another sequence throws `UnitOfWorkCannotSpanEventSequences`. Calls to other services, other databases and immediate appends are outside the unit: rollback does not undo them.
- **Completion:** a constraint or concurrency rejection does not throw. `Commit()` completes the unit without appending anything and `IsSuccess` is false, so always check it. If `unit.IsRetryable`, the refusal was temporary: run the work again in a new unit, after `unit.RetryAfter` when it is set. A constraint or concurrency rejection is never retryable. `Commit()` throws in two ways. A commit that is not admitted (the unit is already completed, or a protected unit is committed by something other than its owner) throws and leaves the unit as it was: nothing was appended and no completion ran. Any failure after the commit was admitted throws as well and completes the unit, whether or not an append was sent: a local failure such as a serialization error sends nothing, while after a transport error it is unknown whether the events were stored. Do not retry on the same unit; when the failure may have reached the kernel, reconcile before retrying. A completed unit cannot be committed or rolled back again (`UnitOfWorkIsAlreadyCommitted`, `UnitOfWorkIsAlreadyRolledBack`): in cleanup code check `unit.IsCompleted` before calling `Rollback()`, or rely on `using`, which rolls back an ordinary unit that was never completed and does nothing for a completed one. An open protected unit is different: disposing it throws `ProtectedUnitOfWorkRequiresOwner`, because only its owner may complete it. Disposing while a commit is in flight also does nothing; the commit finishes the unit.
- **After completion:** continue after `await unit.Commit()`. `unit.TryGetLastCommittedEventSequenceNumber(out var last)` returns true and the highest position the commit appended, false when nothing was appended. Do not call `unit.OnCompleted(callback)` on a unit begun through `UnitOfWorkManager`: a unit holds one completion callback and the manager uses it to stop tracking the unit, so setting your own replaces it.

When one decision spans several event sources and its events must be stored in an exact cross-source order under an explicit guard, stage an ordered batch. Prefer a decision read (`cratis-chronicle-protect-decision`), which derives the guard from what was read; use this alternative only when the code already holds the exact position it decided on:

```csharp
var guard = new ConcurrencyScope(observedTail, EventStreamType: "authorization");
unit.AddEvents(EventSequenceId.Log,
    [new EventForEventSourceId(fromAccountId, debited), new EventForEventSourceId(toAccountId, credited)],
    [new(new EventSourceId("authorization-history"), guard)]);
await unit.Commit();
if (!unit.IsSuccess) return;
```

`AddEvents` copies the events and scopes when it is called, so changing the collections afterwards has no effect, and nothing is sent before `Commit()`, which appends them in the given order together with everything else staged in the unit. A scope that narrows by event source ID is keyed by that source ID; a scope that does not (as above) may use any non-blank label. On conflict, read again and decide again.

With Chronicle ASP.NET Core unit-of-work middleware enabled, use `app.MapPost("/parcels", handler).WithUnitOfWork()` to commit before the minimal API result is returned. For MVC/Razor Pages set `ChronicleAspNetCoreOptions.UnitOfWork.ReportFailuresBeforeResponseStarts` to true (default false). For custom result handling, obtain `IUnitOfWorkCompletionFeature` from `HttpContext.Features`, await `CommitAsync()` before starting the response and inspect the returned unit. Require the feature if persistence is promised.

## Observe the outcome

`using var subscription = eventLog.AppendOperations.Subscribe(observer);` takes an observer of batches of `AppendedEventWithResult` for local instrumentation. For durable handling use a reactor. After acceptance, with `Cratis.Chronicle.Observation`, `var wait = await result.WaitForCompletion(TimeSpan.FromSeconds(5));` checks observer progress. On `!wait.IsSuccess` inspect `TimedOut`, `OutstandingObservers` and `FailedPartitions`; don't append again.
