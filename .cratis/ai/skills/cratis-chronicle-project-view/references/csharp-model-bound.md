<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-model-bound.md -->
# Model-bound projection attributes in C#

## Contents

- Events used below
- Event sources and keys
- Property mappings
- Every handled event and all events
- AutoMap control
- Not supported as attributes
- Read next



Attributes live in `Cratis.Chronicle.Projections.ModelBound`, except `[NoAutoMap]` in `Cratis.Chronicle.Projections` and `[Key]` in `Cratis.Chronicle.Keys`. They go on the read-model type, its properties or its record parameters. `[FromAll]` targets properties only: on a record parameter write `[property: FromAll]`.

## Events used below

```csharp
[EventType] public record OrderPlaced(Guid CustomerId, string Reference, decimal Deposit);
[EventType] public record OrderShipped(string Carrier);
[EventType] public record OrderHeld(string Reason);
[EventType] public record OrderReleased;
[EventType] public record OrderCancelled;
[EventType] public record PaymentReceived(Guid OrderId, decimal Amount);
[EventType] public record AmountCharged(decimal Amount);
[EventType] public record AmountRefunded(decimal Amount);
[EventType] public record ReferenceChanged(string Reference);
[EventType] public record LineAdded(Guid OrderId, Guid LineId, Guid ProductId, int Quantity);
[EventType] public record LineRemoved(Guid OrderId, Guid LineId);
[EventType] public record CustomerRegistered(string Name);
[EventType] public record ProductListed(string Title);
[EventType] public record ProductDelisted;
```

## Event sources and keys

| Attribute | Use |
|---|---|
| `[FromEvent<TEvent>]` on the type | Create or update the instance from `TEvent`, AutoMapping same-named properties. Repeat per event type. |
| `[FromEvent<TEvent>(key: nameof(TEvent.Prop))]` | The instance key is an event property, not the event source id. |
| `[FromEvent<TEvent>(ConstantKey = "summary")]` | Every `TEvent` lands on one shared instance. |
| `[FromEvent<TEvent>(updateOnly: true)]` | Root only: an event for an instance that does not exist is discarded permanently instead of creating one. |
| `[FromEvent<TEvent>(parentKey: nameof(TEvent.Prop))]` on a child type | Route an update event to the child under the parent that property names. |
| `[Key]` on a member | The member that holds the instance key (or the child identity on a child type). |

A property-level mapping attribute (`SetFrom`, `AddFrom`, `Count`, `Join`, ...) subscribes to its event by itself; `[FromEvent<T>]` is needed only for AutoMap or a non-default key.

```csharp
[FromEvent<PaymentReceived>(key: nameof(PaymentReceived.OrderId))]
public record OrderPayment([Key] Guid Id, decimal Amount);
```

## Property mappings

| Attribute | What it does |
|---|---|
| `[SetFrom<TEvent>]` | Set from the event property with the same name. Pass `nameof(TEvent.Other)` when the names differ. |
| `[SetFrom<TEvent>(SetOnce = true)]` | First value wins; later events leave it. A cleared (null) value can be set again. |
| `[SetFromTemplate<TEvent>("${FirstName} ${LastName}")]` | A string built from literal text and event values. Also takes `SetOnce`. |
| `[SetValue<TEvent>(value)]` | Set a constant when `TEvent` occurs. `null` clears. |
| `[SetFromContext<TEvent>(nameof(EventContext.Occurred))]` | Set from event context (occurred, sequence number, correlation id, caused-by). Without an argument it uses the context property named like the member. The path can end in an ISO date part: `"Occurred.WeekYear"`, `"Occurred.Week"`. Also takes `SetOnce`. |
| `[SetFromEventSourceId<TEvent>]` | Set from the event source id. Also takes `SetOnce`. |
| `[AddFrom<TEvent>]`, `[SubtractFrom<TEvent>]` | Add or subtract the numeric event property with the same name, or the named one. |
| `[Increment<TEvent>]`, `[Decrement<TEvent>]` | Plus or minus one per event. |
| `[Count<TEvent>]` | Plus one per event; use for "how many happened". |
| `ConstantKey = "..."` on `Count`, `Increment`, `Decrement` | Count onto one shared instance across event sources. |
| `[ClearWith<TEvent>]` on a nullable member | Set the member to null when `TEvent` occurs. |

```csharp
public record OrderLedger(
    [Key] Guid Id,
    [SetFrom<OrderPlaced>(SetOnce = true)] string Reference,
    [SetFromContext<OrderPlaced>(nameof(EventContext.Occurred))] DateTimeOffset PlacedAt,
    [SetValue<OrderPlaced>("open")]
    [SetValue<OrderCancelled>("cancelled")] string Status,
    [SetFrom<OrderHeld>(nameof(OrderHeld.Reason))]
    [ClearWith<OrderReleased>] string? HoldReason,
    [Count<OrderHeld>] int TimesHeld);

public record OrderBalance(
    [Key] Guid Id,
    [AddFrom<AmountCharged>(nameof(AmountCharged.Amount))]
    [SubtractFrom<AmountRefunded>(nameof(AmountRefunded.Amount))] decimal Charged);
```

A scalar clear (`[ClearWith]` or `[SetValue<TEvent>(null)]` on an ordinary member) needs a nullable member: `string?`, `DateTimeOffset?`. A `[ClearWith]` on a `[Nested]` member is different: it clears the whole nested object and is not subject to this check. On a non-nullable member with a scalar clear the analyzer reports CHR0048, and building the projection throws `CannotClearNonNullableMember` at startup even when CHR0048 is suppressed. A reference type compiled with nullable analysis disabled is not checked, so `#nullable disable` hides the problem for `string`; a value type that is not `Nullable<T>` (`DateTimeOffset`) always fails. Make the member nullable; do not use a placeholder such as `""` for "no value".

## Every handled event and all events

| Attribute on a member | Scope |
|---|---|
| `[FromEvery(contextProperty: nameof(EventContext.Occurred))]` | Set from event context on every event type this projection already handles. Does not widen the subscription. |
| `[FromEvery(property: "Version")]` or `[FromEvery]` | Set from an event property every handled event carries; without arguments the property is named like the member. |
| `[FromAll]`, `[FromAll(contextProperty: ...)]`, `[FromAll(property: ...)]` | Same sources, but subscribes the projection to every event type in the sequence, creating instances keyed by event source id. |

```csharp
[FromEvent<OrderPlaced>]
[FromEvent<OrderShipped>]
public record OrderAudit(
    [Key] Guid Id,
    string Reference,
    [FromEvery(contextProperty: nameof(EventContext.Occurred))] DateTimeOffset LastChanged);
```

`[property: FromAll(contextProperty: "Occurred", UnmatchedJoinFallback = true)]` on a root member also applies the mapping to a join-only event that matches no instance, creating one keyed by the event source id; by default that event is dropped. Turning it on replays the projection. When a join-only event does match, `[FromAll]` counters start from zero and replace the stored value: do not combine them with join-only event types.

Only one every-event mapping can target a member. `[FromAll]` on a child or nested type maps into that object and does not widen the root subscription.

## AutoMap control

- `[NoAutoMap]` on a type turns AutoMap off for it; only explicit mappings run. It also works on a child or nested type.
- `[NoAutoMap]` on one member keeps that member out of AutoMap.
- `[NotProjected]` on a member states that the query serving the model fills it; AutoMap skips it and the analyzer does not report it as unmapped.

## Not supported as attributes

Use the fluent builder for: dictionary entries keyed by event data, a composite key on the root instance, keys taken from event context on `FromEvent`, a child taken from an object on the event (`FromEventProperty`, `AddChild`), initial values, a container name, and excluding children from an every-event mapping.

- `[Join<TEvent>]` on a member takes a payload property of the joined event, and `[SetFromContext<TEvent>]` maps the context of a local event, not of a joined one. For the joined event's context, such as when it occurred, use a fluent join.
- Attributes bind to the type, not to each use of it. One type used for two members (a billing and a shipping address) cannot map differently per member: use separate fluent `Nested` scopes.

## Read next

- [`csharp-model-bound-shapes.md`](csharp-model-bound-shapes.md) — read when the model-bound projection joins, has children or nested objects, removes, or varies by event.
