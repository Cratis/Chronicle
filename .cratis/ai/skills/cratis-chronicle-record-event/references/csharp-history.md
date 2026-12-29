<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/csharp-history.md -->
# Inspect, correct and bootstrap C# history

## Contents

- Read without mutating
- Correct, close or copy
- Import historical entries
- Seed repeatable startup history

## Read without mutating

```csharp
var packedType = store.EventTypes.GetEventTypeFor(typeof(ShipmentPacked));
var history = await eventLog.GetForEventSourceIdAndEventTypes(shipmentId, [packedType]);
var later = await eventLog.GetFromSequenceNumber(position, shipmentId, [packedType]);
var erased = await eventLog.GetFromSequenceNumberWithErasedProperties(position, shipmentId);
var metadata = await eventLog.GetMetadataAt(position);       // null if absent
var found = await eventLog.GetMetadataAt(positions);         // dictionary by position
var any = await eventLog.HasEventsFor(shipmentId);
var next = await eventLog.GetNextSequenceNumber();           // not reserved
var tail = await eventLog.GetTailSequenceNumber(shipmentId);
var relevant = await eventLog.GetTailSequenceNumberForObserver(typeof(PackingReactor));
var filter = new EventSequenceFilter(EventSourceId: shipmentId, EventTypes: [packedType]);
var page = await eventLog.GetPage(EventSequencePageRequest.Forward(null, 50, filter), cancellationToken);
var latest = await eventLog.GetLatest(20, filter);
```

Sequence numbers follow append order, not business time: an event appended with an earlier `occurred:` still gets the next number, so sort by `Occurred` when business time matters. Source/type history accepts stream type, stream ID and source type. The multi-position `GetMetadataAt(positions)` accepts at most 500 positions per call, duplicates included; more throws `TooManyEventLocators`, so read a longer list in chunks. Positions without an event are left out of the result. Tail reads also accept those dimensions and event types; `GetTailSequenceNumberWithCancellation(cancellationToken, shipmentId)` supports cancellation. On a paged read consume `page.Events`; while `page.HasMore`, use `page.Next` with the same direction and filter. The request's count is the page size and must be 1–1000: a larger value throws `ArgumentOutOfRangeException` and is not clamped. To read more, including a full export, loop on `page.Next` while `page.HasMore`, keeping the same direction, filter and `Until` bound. Use `Backward` for reverse navigation, `Until` on the request for an end bound. Filter by source ID/type, stream ID/type, event types and plain tags. For a missing event check the sequence and namespace as well as every filter before writing again.

## Correct, close or copy

Normally append a new business fact. To link a reversal to an original without replacing it, declare `[EventType, CompensationFor<ShipmentPacked>] public record PackingCancelled(string Reason);` and check the `AppendResult`:

```csharp
var reversal = await eventLog.Compensate(position, new PackingCancelled("Shipment cancelled"));
```

Pass no event source: the compensation takes the original's source, stream and subject, and the original is never changed. Check `reversal.IsSuccess`; a rejected compensation reports `AppendError.CompensatedEventNotFound` (no event at that position) or `AppendError.EventTypeDoesNotCompensateEventType` (the type is not declared for the original's type) in `reversal.Errors`. `correlationId`, `tags` and `occurred` can describe the correction. Observers and reducers receive the compensation as an ordinary event and read the original's position from `context.CompensationFor` (`EventSequenceNumber?`, null for other events); never copy the sequence number into the payload. Chronicle does not prevent a second compensation of the same original, and `Compensate` requests no concurrency check: when a fact may be reversed only once, enforce that yourself. A protected decision read cannot guard this call: `Compensate` is an immediate append, and inside a protected decision it is refused with `ImmediateAppendWhileReadsAreProtected`. Serialize the check and the append together per original position: one caller at a time looks for an existing compensation of that position and appends only when there is none. Serializing the appends alone still admits two compensations in turn. The compensating event does pass append constraints, but a constraint sees its payload and routing, not the position it compensates: use one only when the payload or the source already expresses the once-only rule, for example a unique value carried by the compensating type. Appending a compensation changes no read model and reverses no external action by itself: handle the compensating type in every projection, reducer or reactor that must apply the reversal. For mistaken recorded content rather than a later decision use `await eventLog.Revise(position, new ShipmentPacked(correctCount));`.

```csharp
var scope = ClosedStreamScope.ForEventSource(shipmentId);
var closure = await eventLog.CompleteStream(scope, expectedTailSequenceNumber: observedTail);
var closed = await eventLog.IsStreamCompleted(scope);
var closures = await eventLog.GetClosedStreams(scope);
```

Inspect the closure result (`Result<EventSequenceNumber, CompleteStreamError>`): `ExpectedTailMismatch` means the position you passed does not match the scope's current tail, so re-read and decide again, never retry blindly; `AlreadyCompleted` means it was closed earlier (still closed, but not by this call); `EmptyScope` means the scope names no dimension; `DefaultStreamCannotBeCompleted` refuses closing the catch-all stream, which would block every later append. Construct a scope from nonempty source ID/type and/or stream type/ID to choose closure dimensions. `CompleteStream(streamType, streamId)` and `IsStreamCompleted(streamType, streamId)` target a stream; omit the scope on `GetClosedStreams()` for all. A tombstone is not this guard.

```csharp
await eventLog.Redact(position, new RedactionReason(reason));
await eventLog.Redact(shipmentId, new RedactionReason(reason), typeof(ShipmentPacked));
Guid copyJob = await eventLog.Copy(shipmentId, targetId, typeof(ShipmentPacked));
```

Redact by position **or** source; omit the type list for the entire source. Redaction keeps the position and replaces the content with an `EventRedacted` marker (`Cratis.Chronicle.Events`: `Reason`, `OriginalEventType`, `Occurred`, `CorrelationId`, `Causation`, `CausedBy`). Routing identifiers, tags and subject values remain on the event; the marker keeps the causation types, not their property values. Redaction does not reach earlier copies (backups, exports, events forwarded through an outbox) or derived read models by itself, and receiving the marker does not prove downstream cleanup succeeded, so confirm it before reporting an erasure complete. A reactor or reducer that already handles the original event type may add an `EventRedacted` handler to clean up what it derived: a reducer returns the sanitized model or `null` to remove it, a reactor asks the downstream system to delete its copy. Such an observer receives the marker only when the redacted event was of a type it handles, when it reads that position. That filter needs at least one ordinary event type: an observer handling nothing but `EventRedacted` receives the marker for every redaction in the sequence, whatever the original type, so check `OriginalEventType` there. Replayable observers of the affected events are also asked to replay, so review their external effects first.

`Copy` starts a durable job that re-appends the source's events, in sequence order, under the target ID in the same sequence; pass event types to copy only those. Source and target must differ.

- Each copy is a new event with a new sequence number. It keeps the event type and generation, tags, stream and original occurred time; its audit context identifies the copy operation.
- Observers handle every copied event as an ordinary append, so review reactor side effects before starting.
- Personal data is protected again for the target. When the subject was the source ID, whether by default or assigned explicitly with that same value, the target ID becomes the subject; only a subject that differs from the source ID is kept.
- The job is not atomic: when a target append fails (for example on a unique constraint) the job reports the failure and the events already copied stay. Inspect the job and the target history before recovering.
- A resumed job does not duplicate what it already copied. A second `Copy` call is a new job and copies everything again.

Track the returned job, not just its submission.

## Import historical entries

Use `Cratis.Chronicle.Imports`. For a finite input call `await eventLog.Import(entries, cancellationToken: token)` with an enumerable or async enumerable. Supply original metadata on each `EventForEventSourceId`, not in its payload:

```csharp
var entry = new EventForEventSourceId(shipmentId, packed, originalCause) {
    Occurred = occurred, CorrelationId = originalCorrelation, CausedBy = originalIdentity,
    Generation = originalGeneration, SourceSequenceNumber = originalPosition,
    IdempotencyKey = new IdempotencyKey(externalRecordKey)
};
```

The target assigns new positions; the original position is provenance. Use stable entry keys across repeat imports. `ImportOptions` defaults to rejecting invalid input without committing, waiting for commit, four chunks in flight, five chunk attempts, a generated import ID and the server chunk limit. Set `OnInvalid = OnInvalidEvent.Skip` only for an explicitly partial import. `MaxEventsPerChunk` caps chunk size (server limit still applies); tune `MaxChunksInFlight` and `MaxChunkAttempts` for load and connection failures. With `WaitForCommit = false` do not equate submission with commit. Pass an `IProgress<ImportProgress>` to `Import` to track staged vs committed counts.

```csharp
await using var session = await eventLog.BeginImport(importId, cancellationToken: token);
// Open the SAME ordered input at session.EventsAcknowledged; don't resend that prefix.
await session.Add(ReadEntriesFrom(session.EventsAcknowledged), token);
var imported = await session.Complete(token);
```

Nothing reaches the event log before `Complete`. Begin with `eventLog.BeginImport(options)` and store `session.ImportId` durably before the first `Add`, or set `ImportOptions.ImportId` (beginning with an ID that already exists returns that import). On restart, `eventLog.BeginImport(importId)` reattaches; `EventsAcknowledged` (a `long`) counts the entries the kernel already holds, in order and without a gap, so skip that many of the same ordered input and continue. `Complete` waits for every chunk to be acknowledged, closes staging and, unless `WaitForCommit = false`, waits for the commit. `Abandon` discards everything staged and commits nothing. Disposing an incomplete session leaves it open on the kernel for reattachment until its staging retention runs out. A plain `Import(...)` call with a generated ID cannot be resumed after the process dies, so use the session form, or a fixed `ImportOptions.ImportId`, for long-running imports. Subscribe to `session.Progress` while adding. Inspect `State`, `IsSuccess`, `EventsStaged`, `EventsCommitted`, `AlreadyAppended`, `FirstSequenceNumber`, `LastSequenceNumber`, `FailureReason`, `RejectedCount` and `Rejections` (index/type/reasons). Successful completion under skip policy still requires reconciling rejected entries.

## Seed repeatable startup history

```csharp
using Cratis.Chronicle.Seeding;

public class PackingSeed : ICanSeedEvents
{
    public void Seed(IEventSeedingBuilder builder) => builder
        .For("demo-parcel", new[] { new ShipmentPacked(2) })
        .ForNamespace("training").ForEventSource("training-parcel", [new ShipmentPacked(1)]);
}
```

Discovered seeders declare globals or namespace-specific entries. `For<TEvent>` groups homogeneous events; `ForEventSource` accepts mixed types. Both accept `(id, streamType, streamId, events, eventSourceType?)`. `ForEvents(entries)` takes individual routes. Preserve membership, multiplicity and routing for idempotent reconciliation. For explicit bootstrap use `var seeds = store.CreateEventSeeding(); seeds.ForEvents(entries); await seeds.Register();`. Unscoped `For`/`ForEventSource`/`ForEvents` entries are global: the kernel applies them to every existing namespace and every namespace created later. Chronicle does not distinguish development from production seeds, so gate sample data by build or runtime configuration and scope it with `ForNamespace(...)`. The globals from discovered seeders are the program's declaration, owned by `ChronicleOptions.ProgramIdentifier` (the entry assembly name when unset). Each startup replaces the stored declaration, even with an empty set, so removing or scoping a global seeder stops it reaching namespaces created afterwards; if a discovered seeder fails to activate or seed, the previous declaration stays and the next registration retries. Give each program sharing a store a distinct, stable `ProgramIdentifier`. Globals added explicitly through `eventStore.Seeding` or a `CreateEventSeeding()` buffer are append-only and stay stored. Neither path retracts events already appended to existing namespaces; those need separate, deliberate remediation. Seeds are appended in batches of 100 and a batch is validated as a whole: one constraint violation leaves every entry of that batch unseeded, registration still succeeds, and the client is not told. Verify the history even on successful registration: check server logs for a rejected seed batch and re-register corrected entries with a fresh buffer. Global seeds reach a newly created namespace asynchronously, with no guarantee that they arrive before the application's first write, so never let startup logic depend on seeded events being present. Opening a store creates only its `Default` namespace; another namespace is created when the store registers a reactor or reducer in it or first attempts an append there (even a refused one), not by reading. `ForNamespace(...)` limits where a seed goes; it does not change that order. A buffer holding an entry with non-default routing needs a kernel that supports routed seeds: against an older kernel `Register()` throws `EventSeedingRoutingNotSupported` before sending anything, including the buffer's unrouted entries; upgrade the kernel, then register again.
