<!-- cratis-ai-managed: skills/cratis-chronicle-record-event/references/csharp.md -->
# Record events with the C# client

## Contents

- Record one fact
- Common mistakes
- Property types in events
- Route one decision
- Schedule a later fact
- Choose a conditional path

## Record one fact

Add `Cratis.Chronicle` to the writer project and connect to a running kernel. Names are illustrative. For local development:

```csharp
using System;
using Cratis.Chronicle;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

using var client = new ChronicleClient(ChronicleConnectionString.Development);
var store = await client.GetEventStore("Dispatch", "depot-east");
var eventLog = store.EventLog;
var shipmentId = new ShipmentId(Guid.NewGuid()); // keep this ID for later facts about the same shipment
var result = await eventLog.Append(shipmentId, new ShipmentPacked(3));
if (!result.IsSuccess)
{
    // Return a refusal: inspect ConstraintViolations, ConcurrencyViolation and Errors.
    return;
}
var position = result.SequenceNumber;

public record ShipmentId(Guid Value) : EventSourceId<Guid>(Value);
[EventType]
public record ShipmentPacked(int Cartons);
```

## Common mistakes

- Await the append and inspect `IsSuccess`; returning a result does not mean the fact was accepted.
- For related facts reuse the source ID, not a new GUID per append.

In a configured host inject `IEventLog` for the intended store/namespace; select a different sequence only deliberately (`store.GetEventSequence(id)`). The client discovers event types in its configured assemblies. The parameterless `[EventType]` is the default: the ID is the type name, at the first generation. Pin an explicit ID such as `[EventType("shipment-packed")]` only to keep a stored ID stable across a type rename, to resolve a name collision, or to match an ID another system publishes. For an incompatible shape pin the same ID with `generation: 2` and supply the migration (`cratis-chronicle-evolve-event`). Each generation of a type ID is represented by exactly one type: two types that resolve to the same ID and generation make event type discovery fail at startup with `MultipleEventTypesWithSameIdFound`, before any append. Keep a superseded shape only as an earlier generation of the current type, with `[EventTypeGenerationFor<ShipmentPacked>(1)]` in place of `[EventType]`; never as a second `[EventType]` under the same ID. `[Tombstone]` is obsolete and has no effect; use `[ClosesStream]` on a closing event type. The Chronicle analyzer warns on a nullable property of an event type: record an optional fact as a separate event type instead.

`IsSuccess` is true only when none of these holds. Branch on the cause rather than reporting one generic failure:

| Check | Meaning | Response |
| --- | --- | --- |
| `HasConstraintViolations` (`ConstraintViolations`) | An append constraint refused the fact, or the content does not match the type's registered schema (for example a missing required property) | Business refusal; report the named rule, do not retry. A schema refusal has `ConstraintType` `ConstraintType.Schema` (`Cratis.Chronicle.Events.Constraints`) and the failing JSON path in `Details["path"]`; `Errors` stays empty. Report the path and fix the producer of the content: the same payload is refused again |
| `HasConcurrencyViolations` (`ConcurrencyViolation`) | A competing write moved the guarded history | Read again, decide again, then append |
| `HasErrors` (`Errors`) | The kernel could not record it | With `IsRetryable`, retry unchanged after `RetryAfter`. A keyed append whose error starts with `IdempotencyKeyUnsettled` is also retryable although `IsRetryable` is false ([keyed appends](csharp-coordination.md)). `EventSourceIsBeingMerged`: nothing was written because a rehearsal or branch merge into that source is running; retry after `RetryAfter`. Otherwise surface the failure |

A refused append records nothing; use `SequenceNumber` only after success. `WasAlreadyAppended` on a successful result means the same idempotency key was already recorded: nothing new was written.

## Property types in events

Chronicle describes each event type with a schema derived from the record, and uses it to read stored content back. Read models follow the same rules.

- **Default:** primitives, enums, nested records, collections, and `ConceptAs<T>` value types (`using Cratis.Concepts;`) (stored as their underlying primitive).
- **Money and other exact amounts:** `decimal`, or a concept wrapping one. Chronicle keeps the value a decimal through event storage, projections and read-model sinks and never converts it to binary floating point; `double` and `float` stay floating point. The storage provider still limits the range and scale a read-model column holds.
- **Never encode a fact as an absent member:** a nullable member holding `null` and a member missing from the stored content read back the same, as `null`, and a missing non-nullable member can read back as the type's default. Record "this did not happen" or "not yet known" as its own event type.
- **Location, route or area:** `Point` (longitude first, then latitude), `LineString` and `Polygon` from `Cratis.Geospatial`, e.g. `new Point(10.456, 42.123)` or `new Polygon(Shell: new LinearRing(points), Holes: [])`. A ring's first and last point are the same. Projections copy them with auto-mapping; never split a geometry into coordinate properties.
- **A type with its own JSON converter (edge case):** when the converter writes a different shape than the type's members, declare that shape with `[JsonSchemaType(typeof(string))]` (`Cratis.Chronicle.Schemas`) beside `[JsonConverter]`. It changes only the schema, not serialization, and keeps `[PII]` and nullability.

## Route one decision

Every event carries four routing values: event source type, event source ID, stream type and stream ID.

- **Default:** supply only the source ID; the other three take their defaults. This is right while every event of an entity shares one history and one guard.
- **Event source definition:** declare one when the same kind of entity is written from several places and the routing names must agree, or when the entity has parts with their own lifecycle or concurrency (a stream per month or process step, a stream that closes on its own, an observer for one stream). The definition supplies the source type and the stream type; the caller supplies the source ID and may supply a stream ID, which takes its default when omitted.
- **Free-form route (edge case):** pass the routing values directly only when the writer already owns a routing convention and no definition is wanted.

Use `Cratis.Chronicle.EventSources` to declare a route shared by writers:

```csharp
[EventSource("Shipment", Description = "Depot shipment", Concurrency = ConcurrencyDimensions.EventSourceId)]
[EventStream("Packing")]
public class Shipment : IEventSource;
```

`store.EventSources.All` lists definitions; `GetFor(typeof(Shipment))` or `GetFor("Shipment")` resolves one. A stream declaration can also specify `Description` and `Concurrency`. Supply the stream **instance**; unknown names or contradictory explicit metadata are refused.

```csharp
var routed = await eventLog.AppendThroughEventSource(typeof(Shipment), shipmentId, packed,
    eventStream: "Packing", eventStreamId: packingRunId);
var batch = await eventLog.AppendMany(shipmentId, new object[] { packed, sealedCarton });
var mixed = await eventLog.AppendMany([
    new EventForEventSourceId(shipmentId, packed) { EventSource = typeof(Shipment), EventStream = "Packing", EventStreamId = packingRunId },
    new EventForEventSourceId(depotId, spaceReleased, cause) { Occurred = releaseTime }
]);
```

These are alternatives. `eventLog.Append<Shipment>(shipmentId, packed, eventStream: "Packing", eventStreamId: packingRunId)` is the generic form of `AppendThroughEventSource`, and `AppendMany<Shipment>(...)` of `AppendManyThroughEventSource`, which routes one source's batch through a definition. Append through the definition rather than repeating its source type or stream name as free-form strings at call sites. The definition's name and its stream names are stored on every event, so renaming one is a data change, not a refactoring: stored events keep the old name and observers that filter on the new name do not see them. A definition route is checked before anything is sent: `UnknownEventSource` (the definition is not registered in this store), `EventStreamDoesNotBelongToEventSource` (the named stream is not declared on it) and `EventRoutingContradictsEventSource` (an explicit `eventSourceType` or `eventStreamType` differs from the definition) are thrown, not returned in the result. Fix the route; do not drop the definition to make the append pass. Check `IsSuccess` before consuming `SequenceNumbers`. For a free-form route use `eventSourceType`, `eventStreamType`, `eventStreamId`; absent overrides use the default source type, all-stream type and default stream ID. Use `occurred:` for historical time (otherwise approximately append time), `correlationId:` for the operation, `subject:` to override the subject derived from a `[property: Subject]` member. Ordinary append records the current identity, not an import entry's `CausedBy`.

The default optimistic strategy isn't a guard for an earlier decision read (first append into an empty scope isn't checked by default). Pass `concurrencyScope: new ConcurrencyScope(observedTail, EventSourceId: shipmentId)` from `Cratis.Chronicle.EventSequences.Concurrency`, or `concurrencyScopes:` keyed by source for mixed entries. Re-decide after a conflict; see `cratis-chronicle-protect-decision`.

## Schedule a later fact

The kernel stores a keyed event and appends it once when it is due; it needs a kernel that supports scheduled appends, otherwise `ScheduledAppendsNotSupported` is thrown and nothing is sent.

```csharp
var result = await eventLog.AppendManyWithSchedules(
    [new EventForEventSourceId(trialId, new TrialGranted(days))],
    [new ScheduledEvent($"trial:{trialId}", DateTimeOffset.UtcNow.AddDays(days), new EventForEventSourceId(trialId, new TrialExpired()))]);
```

- `AppendManyWithSchedules` commits the events and the schedules together, or neither; inspect `result.Schedules`. A refused event or schedule, or a key being delivered at that moment, refuses the whole call. Inside a unit of work use `unitOfWork.AddScheduledEvents(eventSequenceId, schedules)`; an Arc command returns `ScheduledAppend` values beside its events (`cratis-arc-declare-command`).
- `ScheduleAppend(key, due, eventSourceId, @event, ...)` schedules alone and returns `ScheduleAppendResult` (`Status`: `Scheduled`, `AlreadyScheduled`, `Delivering`, `Rejected`; `IsScheduled`, `Revision`, `Errors`). The same key while pending replaces it.
- `CancelScheduledAppend(key)` returns `CancelScheduledAppendResult`. `IsCancelled` is true for `Cancelled` or `AlreadyCancelled`; other `Status` values are `NotFound`, `Delivered`, `Delivering` and `Failed`. A cancel and the delivery cannot both win. `GetScheduledAppend(key)` and `GetScheduledAppends(eventSourceId?, state?, limit?)` (default 100, at most 1000) list them, earliest due first.

## Choose a conditional path

- [Append coordination](csharp-coordination.md): tags, enrichment, operation builders, keyed retries, prepared content, transactional completion and observer progress.
- [History and bootstrap](csharp-history.md): reads, correction, closure, copy, redaction, import sessions and seeds.

**Not supported in this SDK:** a public prepared-batch append (use atomic `AppendMany` for a batch or `Prepare` for a single serialized snapshot); manual reopening on `IEventSequence` (use an authorized administrative workflow, not a different stream ID); a named-tag predicate on `EventSequenceFilter` or any other typed named-tag query (look events up through `IEventSequences.QueryEventsWithNamedTags` in the `Cratis.Chronicle.Contracts` gRPC contract; an event store subscription's `WithNamedTag(name, value)` filters what the subscription forwards and is not a lookup).
