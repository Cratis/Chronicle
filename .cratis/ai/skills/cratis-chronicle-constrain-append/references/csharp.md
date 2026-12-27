<!-- cratis-ai-managed: skills/cratis-chronicle-constrain-append/references/csharp.md -->
# Append constraints with the C# client

## Contents

- Reserve and release a property
- Map tuples and alternative claims
- Occurrence rather than property
- Close and reopen a write scope
- Registration, failures and repair
- In an Arc command

## Reserve and release a property

Reference `Cratis.Chronicle`. Names are illustrative. With a connected `IEventStore store`, include both event types in the store's registered artifacts. For a positional record, target the **property**, not the constructor parameter:

```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;

[EventType]
public record PickupCodeAssigned([property: Unique("PickupCode", "Code already assigned")] string Code);

[EventType, RemoveConstraint("PickupCode")]
public record LockerEmptied;
```

In a disposable namespace, append `await store.EventLog.Append("locker-1", new PickupCodeAssigned("A7"))`, then the same event to `"locker-2"`. Only the first result should have `IsSuccess`. Append `new LockerEmptied()` to `"locker-1"`; the second assignment should now succeed. If both initial appends succeed, check store registration, event sequence and namespace before relying on the rule. `store.Constraints.HasFor("PickupCode")` checks local discovery, not kernel enforcement.

By default the comparison is case-sensitive and `PerEventSource` replaces the owner's previous claim. Assigning the current value again succeeds for that owner. `[Unique]` also works on a property typed as a `ConceptAs<T>`: the underlying value is compared, so keep the concept type on the event. For multiple simultaneous codes, declare `[property: Unique("PickupCode", Mode = UniqueConstraintMode.PerValue)]`. To drop just one, put `[RemoveConstraint("PickupCode", Properties = new[] { nameof(CodeReleased.Code) })]` on a `CodeReleased(string Code)` event. No properties means release all for that owner in scope. Repeat the attribute for different rules, or use it on several ending events. Use a stable explicit name for shared declarations and removers; otherwise the attribute derives identity from the annotated member. Shared property declarations must agree on retention mode.

## Map tuples and alternative claims

Replace the property attributes with a dedicated definition when multiple fields, comparison or scope need to be explicit. Here each event carries the two indicated string properties; use registered event records for every type.

```csharp
public class DepotCodeRule : IConstraint
{
    public void Define(IConstraintBuilder builder) => builder
        .ForEventLog()
        .PerEventStreamType()
        .Unique(u => u.WithName("DepotCode")
            .On<CodeIssued>(e => e.Depot, e => e.Code)
            .On<CodeImported>(e => e.Site, e => e.ExternalCode)
            .IgnoreCasing()
            .WithMode(UniqueConstraintMode.PerValue)
            .RemovedWith<CodeWithdrawn>(e => e.Depot, e => e.Code)
            .RemovedWith<LockerEmptied>()
            .WithMessage("{PropertyName} is already reserved"));
}
```

Specify each claiming type once, selecting property paths (not computed expressions) in tuple order. Map the same order on a value-specific remover. A claiming event with every constrained property null releases the owner's claim in the default `PerEventSource` mode; in `PerValue` it changes nothing. A remover's properties count only in `PerValue`: otherwise it releases the claim whatever value it names. Runtime type mappings can use `u.On(eventType, new[] { "Depot", "Code" })`, `u.RemovedWith(removalType, new[] { "Site", "ExternalCode" })` or `u.RemovedWith(removalType)` with registered `EventType` values. Missing paths fail definition. A dedicated property definition without `WithName` uses its owner identity; without an owner supply the name.

A definition class only declares. The analyzers report a violation as a build error: `CHR0017`, `CHR0018` and `CHR0020`; their meanings are in the `cratis-code-review` (where installed) skill, `references/csharp-diagnostics.md`.

Select `.PerEventSourceType()`, `.PerEventStreamType()` or `.PerEventStreamId()` **before** declaring a unique rule; each partitions by one more dimension. Otherwise all sources compete for the tuple in that namespace and sequence. `.ForEventLog()` is `.ForEventSequences(EventSequenceId.Log)` (`Cratis.Chronicle.EventSequences`); e.g. `.ForEventSequences(new EventSequenceId("dispatch"))` selects another sequence. Sequence selection applies to the builder's built definitions. Attribute equivalent on `Unique` or `ClosesStream`: `EventSequences = new[] { "event-log" }`. Empty means all sequences independently; merged selections union, with unrestricted winning.

## Occurrence rather than property

`[EventType, Unique("DispatchDecision")]` on an event record limits it to once per source; the same named `RemoveConstraint` starts another cycle. Or in `Define`, group mutually exclusive facts and union their removers:

```csharp
builder.Unique<DispatchAccepted>(v => $"Decision already recorded for {v.ConstraintName}", name: "DispatchDecision")
       .Unique<DispatchDeclined>(name: "DispatchDecision")
       .RemovedWith<DispatchReset>();
```

`RemovedWith<T>()` on the outer builder attaches to the last occurrence declaration. A grouped rule uses one message callback (the first), so put the desired message on the first declaration. A standalone `Unique<T>()` uses the event type ID as name. Supply `message: "Decision already recorded"` for a fixed template. For a computed property-rule message use `u.WithMessage(v => $"Reservation conflict: {v.ConstraintName}")`. Unlike a definition-time factory these delegates receive the actual violation at client message resolution; `{DetailKey}` substitutions follow. Empty output retains the kernel message.

## Close and reopen a write scope

```csharp
using Cratis.Chronicle.EventSequences;

[EventType, ClosesStream(Name = "RouteClosure", Dimensions = ClosedStreamDimensions.EventStreamId,
    EventStreamIdFrom = nameof(RouteClosed.RouteId), ReopenedBy = new[] { typeof(RouteReopened) })]
public record RouteClosed(string RouteId);
[EventType] public record RouteReopened(string RouteId);
```

Equivalent in `Define`: `builder.ClosesStreamOn<RouteClosed>(c => c.PerEventStreamId().EventStreamIdFrom(e => e.RouteId).ReopenedBy<RouteReopened>(), name: "RouteClosure");`. Register either form. Without a property the ID comes from append metadata. A property adds the stream-ID dimension and must exist on every closing/reopening type and supply a nonempty ID. Without explicit dimensions the key combines source ID, stream type and stream ID. To replace this default, combine `ClosedStreamDimensions.EventSourceId`, `EventSourceType`, `EventStreamType`, `EventStreamId` flags or call the corresponding `PerEventSourceId()`, `PerEventSourceType()`, `PerEventStreamType()`, `PerEventStreamId()` on the **closing** builder. Omitted dimensions do not restrict the closure. Repeat `ReopenedBy<T>()` for other reopening facts. Without reopeners, ordinary appends cannot lift the closure. Same-name closing declarations must agree on dimensions and property; reopening clears only that owner's exact closure, not another rule or a manual closure. Reads still work.

## Registration, failures and repair

Let store startup discover and register artifacts before serving writes. With explicit artifacts, call `artifacts.RegisterEventType<PickupCodeAssigned>().RegisterEventType<LockerEmptied>()`; for a dedicated rule also register its event types and `artifacts.RegisterConstraint<DepotCodeRule>()` (or `RegisterConstraint(typeof(DepotCodeRule))`). When managing discovery explicitly, `await store.Constraints.Discover()` collects provider declarations and `await store.Constraints.Register()` sends the store's prepared definitions. Inspect with `GetFor(name)` after `HasFor(name)`. For provider integrations, `ICanProvideConstraints.Provide()` returns an immutable list of definitions; `builder.AddConstraint(definition)` adds a prepared one and `builder.Build()` returns the built list. The inner unique builder's `Build()` produces one definition; ordinary `Unique(callback)` already calls it.

A declaration that cannot be built throws while constraints are discovered, before any append. Fix the declaration:

| Failure | Cause |
| --- | --- |
| `PropertyDoesNotExistOnEventType` | A unique rule, or a closing or reopening declaration, names a property the event type does not have |
| `NoEventTypesAddedToUniqueConstraint` | A unique rule was built without any `On<TEvent>(...)` |
| `MissingNameForUniqueConstraint` | A unique rule has no explicit name and no owning constraint type to derive one from |
| `NoUniqueEventTypeConstraintToRemove` | `RemovedWith<T>()` on the outer builder has no preceding occurrence rule (`Unique<TEvent>()`) to attach to |
| `EventTypeAlreadyAddedToUniqueConstraint` | One unique rule maps the same event type twice with `On` |
| `ConflictingUniqueConstraintModes` | `[Unique]` properties that share a name declare different `Mode` values |
| `DuplicateConstraintNames` | Two rules built in one `Define` resolve to the same name. Occurrence rules that share a name are grouped instead, and so are closing declarations |
| `MissingNameForClosesStreamConstraint` | A closing declaration has an empty name; the empty name is reserved for manual closures |
| `ConflictingClosesStreamDeclarations` | Closing declarations that share a name differ in dimensions or stream-ID property, or a closing declaration shares its name with another kind of rule |

One failure comes later, when the definitions are registered with the kernel: `ClosesStreamConstraintsNotSupported` means the connected kernel has no closing-event constraints. Upgrade the kernel before registering closing declarations.

For an unsuccessful append, distinguish `result.IsRetryable` (transient refusal, no new events written; honor `result.RetryAfter` or back off and retry unchanged, preserving idempotency keys) from `result.ConstraintViolations`. For example, `result.ConstraintViolations.Any(v => v.ConstraintType == ConstraintType.Unique && v.ConstraintName.Value == "PickupCode")` identifies the domain conflict. Do not convert other failures into “code taken.” `UniqueEventType` is an occurrence violation; `Schema` means the event content does not match its registered schema and `Unknown` is a refusal the kernel could not classify, so treat neither as a business collision; `StreamClosed` is a closed-scope refusal: every one is the violation named `closed-stream`, whatever `Name` the closing declaration has. That `Name` identifies the closure owner, reported in `Details[WellKnownConstraintDetailKeys.ClosedBy]` and as `ClosedBy` from `GetClosedStreams()` (empty or null for a manual closure); match the refusal on `closed-stream` and use `ClosedBy` only to tell owners apart. Inspect `EventTypeId`, `SequenceNumber`, `Message` and `Details`; `WellKnownConstraintDetailKeys` includes `PropertyName`, `PropertyValue`, `ClosedBy` and `ClosedAtSequenceNumber`. Avoid logging sensitive values. `store.Constraints.ResolveMessageFor(v)` resolves a known local rule's callback/template, leaving unknown rules alone. Ordered batch validation includes earlier claims/releases in the batch; rejection writes none of the batch.

For repair, on an authorized operator connection use `await services.ConstraintIndexes.ReindexConstraints(new ReindexConstraintsRequest { EventStore = "dispatch", Namespace = "default", EventSequenceId = "event-log", ConstraintNames = new[] { "PickupCode" } })` (`Cratis.Chronicle.Contracts.Events.Constraints.Operator`). An empty list selects all applicable indexed rules. Check command success before using `Response` as a job ID; follow that ID in Jobs until `CompletedSuccessfully`, then verify contention. Reindexing closures, unlike registration, applies history; redacted payload IDs may prevent reconstruction without a matching snapshot. Index updates and event writes are not crash-atomic. Do not treat startup or job acceptance as proof the storage index enforces uniqueness. Kernel upgrades that touch stored claims, the skipped-duplicates report and a rebuild that does not finish are in `references/operations.md`.

**Not supported in this SDK:** no append constraint for cross-namespace/sequence uniqueness, arbitrary counts or balance predicates. Route competing claims to one authoritative scope; for decisions over previously read events use `cratis-chronicle-protect-decision`, not a preflight lookup.

## In an Arc command

When a constraint refuses the events an Arc command produces, the command fails as invalid and none of the events in that rejected batch are stored. Events an earlier immediate append or explicit commit already persisted stay persisted. Every violation, whatever its kind, becomes one entry in the result's `ValidationResults`:

| Member | Value |
| --- | --- |
| `Severity` | `Error` |
| `Reason` | `ValidationResultReason.ConstraintViolation`, serialized as `constraintViolation` |
| `ReasonDetail` | The constraint name |
| `Message` | The constraint's message |
| `Members` | The violating property in camel case when the violation's details carry `PropertyName`; otherwise empty |

Branch on `Reason` and `ReasonDetail`, never on the message. Clients select their text by constraint name, so give every rule a stable explicit name and treat renaming it as a breaking change for them. A lookup in a validator or the handler does not reserve the value; it never replaces the constraint.
