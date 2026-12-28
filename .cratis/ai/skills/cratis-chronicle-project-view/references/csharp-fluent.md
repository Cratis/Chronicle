<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-fluent.md -->
# Fluent projection builder in C#

## Contents

- Declare a projection
- Projection scope
- Keys
- Property operations
- Dictionary entries
- Base event types
- Every handled event and all events
- Read next



Use the builder when the read model cannot carry the mapping; the default is model-bound attributes. Events are the ones declared in the model-bound reference.

## Declare a projection

```csharp
using Cratis.Chronicle.Projections;

public record Order(Guid Id, Guid CustomerId, string Reference, string CustomerName, string? Carrier, IEnumerable<OrderLine> Lines);
public record OrderLine(Guid LineId, Guid ProductId, int Quantity, string ProductTitle);

public class OrderProjection : IProjectionFor<Order>
{
    public void Define(IProjectionBuilderFor<Order> builder) => builder
        .From<OrderPlaced>()
        .From<OrderShipped>()
        .Join<CustomerRegistered>(j => j
            .On(m => m.CustomerId)
            .Set(m => m.CustomerName).To(e => e.Name))
        .Children(m => m.Lines, lines => lines
            .IdentifiedBy(l => l.LineId)
            .From<LineAdded>(f => f.UsingParentKey(e => e.OrderId).UsingKey(e => e.LineId))
            .RemovedWith<LineRemoved>(r => r.UsingParentKey(e => e.OrderId).UsingKey(e => e.LineId)))
        .RemovedWith<OrderCancelled>();
}
```

The class is discovered; nothing is registered by hand. `From<TEvent>()` without a callback AutoMaps same-named properties and keys the instance by event source id.

## Projection scope

Methods on `IProjectionBuilderFor<T>` (root only):

| Method | Effect |
|---|---|
| `FromEventSequence(id)` | Read another event sequence than the event log. |
| `ContainerName(name)` | Store under this collection or table name instead of the naming-policy default. Every projection of the read model must use the same name. Arc's injected `IMongoCollection<T>` and `IMongoDatabase.GetCollection<T>()` still resolve the naming-policy default: get the collection by the explicit name (`database.GetCollection<T>("name")`) or read through `IReadModels`. |
| `Passive()` | Compute on read; store nothing. Only the stream whose event source id is the requested key is read, so never combine it with `UsingKey` or events from other sources. |
| `NotRewindable()` | Marks the definition non-rewindable; does not block observer replay. |
| `VariantOf<TIdentity>(m => m.Id)`, `EntersOn<TEvent>()` | Declare a variant; see [Variants](csharp-fluent-shapes.md#variants). |

Methods available at root, in `Children` and in `Nested`:

| Method | Effect |
|---|---|
| `From<TEvent>(...)` | Create or update from an event. `TEvent` can be a base type or interface; see [base event types](#base-event-types). |
| `Join<TEvent>(...)` | Enrich from an event of another source. |
| `FromEvery(...)`, `FromAll(...)` | Map on every handled event, or on all events in the sequence. |
| `RemovedWith<TEvent>(...)` | Remove the instance or child. |
| `RemovedWithJoin<TEvent>(...)` | Child scope only: remove the matching child from every parent. At root it removes nothing; see [Removal](csharp-fluent-shapes.md#removal). |
| `Children(m => m.Items, ...)`, `Nested(m => m.Part, ...)` | Child collection, single optional object. |
| `NoAutoMap()`, `AutoMap()` | Turn AutoMap off for this scope and below, or back on in a nested scope. |
| `WithInitialValues(() => new T(...))` | Starting state for a new instance; the callback runs once when the definition is built and event mappings apply on top. A `Children` collection in it is dropped from the root write. |

## Keys

Inside `From`, `Join` and `RemovedWith` callbacks:

| Method | Key |
|---|---|
| none | event source id |
| `UsingKey(e => e.Prop)` | an event property |
| `UsingKeyFromContext(c => c.Prop)` | an event-context value |
| `UsingConstantKey("summary")` | one shared instance for all events |
| `UsingCompositeKey<TKey>(k => k.Set(x => x.A).To(e => e.A).Set(x => x.B).ToEventContextProperty(c => c.Occurred))` | several values forming a key object |
| `UsingParentKey(e => e.Prop)`, `UsingParentKeyFromContext(...)`, `UsingParentCompositeKey<TKey>(...)`, `UsingConstantParentKey("...")` | in a child scope, the parent instance the event belongs to |

```csharp
public record PaymentKey(Guid OrderId, DateTimeOffset Received);
public record Payment(PaymentKey Id, decimal Amount);

public class PaymentProjection : IProjectionFor<Payment>
{
    public void Define(IProjectionBuilderFor<Payment> builder) => builder
        .From<PaymentReceived>(f => f
            .UsingCompositeKey<PaymentKey>(k => k
                .Set(x => x.OrderId).To(e => e.OrderId)
                .Set(x => x.Received).ToEventContextProperty(c => c.Occurred)));
}
```

Use the same key structure for every event that targets the same instance.

For a weekly bucket take the ISO date parts from the context: `ToEventContextProperty(c => c.Occurred.WeekYear())` and `ToEventContextProperty(c => c.Occurred.Week())` (extension methods from `using Cratis.Chronicle.Properties;`). Always pair `Week()` with `WeekYear()`, never with the calendar `Occurred.Year`: around New Year a date can belong to week 1 of the next week-year or week 52/53 of the previous one. Do not add computed week fields to events.

## Property operations

| Call | Effect |
|---|---|
| `Set(m => m.P).To(e => e.Q)` | Set from an event property. |
| `Set(m => m.P).ToValue(value)` | Set a constant. |
| `Set(m => m.P).ToEventSourceId()` | Set from the event source id. |
| `Set(m => m.P).ToEventContextProperty(c => c.Occurred)` | Set from event context, including `c.CausedBy.Subject`. |
| `SetOnce(m => m.P).To(...)` and the other `To...` forms | First value wins; a cleared value can be set again. |
| `Set(m => m.P).ToTemplate("${FirstName} ${LastName}")` | Build a string from literal text and event values. Use `SetOnce(m => m.P).ToTemplate(...)` to keep the first value. |
| `From<TEvent>(f => f.UpdateOnly()...)` | Root only: an event for an instance that does not exist is discarded permanently instead of creating one. Refused on child and join handlers. |
| `Clear(m => m.P)` | Set a nullable member to null. |
| `Add(m => m.P).With(e => e.Q)`, `Subtract(m => m.P).With(e => e.Q)` | Add or subtract an event value. |
| `Increment(m => m.P)`, `Decrement(m => m.P)`, `Count(m => m.P)` | Plus one, minus one, count events. |
| `SetThisValue().To(e => e.Q)` | In a child scope of primitive values, the child itself is the value. |

```csharp
.From<OrderPlaced>(f => f
    .SetOnce(m => m.PlacedBy).ToEventContextProperty(c => c.CausedBy.Subject)
    .Set(m => m.Status).ToValue("open")
    .Add(m => m.Total).With(e => e.Deposit))
.From<OrderReleased>(f => f.Clear(m => m.HoldReason))
```

## Dictionary entries

A read-model member of type `IDictionary<string, TValue>` holds one entry per key resolved from each event. Every operation has an overload taking the dictionary and a key selector over the event, or over the event context.

```csharp
public record ProductSales(Guid Id, IDictionary<string, long> UnitsByProduct, IDictionary<string, int> LinesByUser);

public class ProductSalesProjection : IProjectionFor<ProductSales>
{
    public void Define(IProjectionBuilderFor<ProductSales> builder) => builder
        .From<LineAdded>(f => f
            .UsingKey(e => e.OrderId)
            .Add(m => m.UnitsByProduct, e => e.ProductId).With(e => e.Quantity)
            .Count(m => m.LinesByUser, c => c.CausedBy.Subject))
        .From<LineRemoved>(f => f
            .UsingKey(e => e.OrderId)
            .RemoveKey(m => m.LinesByUser, c => c.CausedBy.Subject));
}
```

- Overloads: `Set`, `SetOnce`, `Add`, `Subtract`, `Increment`, `Decrement`, `Count`, `RemoveKey`.
- Keys are strings. A key from event content must not be empty, contain `.`, `[`, `]` or a null character, or start with `$`; such an event fails on its partition. A missing or null key skips the mapping for that event.
- A key from event context or the causing identity is not checked, and a `.` in it nests the value. Key by `CausedBy.Subject`, not by a user name or email.
- An event property the event type does not have fails at registration.

## Base event types

`From<TBase>()` accepts a base type or an interface and registers every known event type assignable to it, each with the same mappings, key and parent key. It works at the root, in `Children` and in `Nested`.

- Add `From<TConcrete>()` for an exception. The two are combined: the concrete registration wins on conflicting properties and supplies the key and parent key, whatever the call order.
- Event types not assignable to `TBase` are not included; mapping every event type in the sequence is `FromAll`.

## Every handled event and all events

```csharp
.FromEvery(e => e
    .Set(m => m.LastChanged).ToEventContextProperty(c => c.Occurred)
    .ExcludeChildProjections())
```

| Scope | Operations |
|---|---|
| `FromEvery(...)`: every event type the projection already handles, including child events | `Set(...)` and `SetOnce(...)` with `ToValue`, `ToEventSourceId`, `ToEventContextProperty`; `ExcludeChildProjections()` keeps child events from triggering it. |
| `FromAll(...)`: every event type in the sequence, creating instances keyed by event source id by default. Combines with `From<T>`: that event applies these mappings once, with its configured key. Child-only events apply to the parent, using the child's parent key; there is no `ExcludeChildProjections()` | `Set`, `SetOnce`, `Count`, `Increment`, `Decrement`, each of the counters also with a dictionary and an event-context key selector, such as `Count(m => m.ByType, c => c.EventType.Id)`. |

Join-only events with `FromAll`: read [Joins](csharp-fluent-shapes.md#joins) first.

## Read next

- [`csharp-fluent-shapes.md`](csharp-fluent-shapes.md) — read when the fluent projection joins, has children or nested objects, removes, or varies by event.
