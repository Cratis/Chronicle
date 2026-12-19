<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-storage.md -->
# Replay, indexes and sinks of a projection in C#


## Reads during a replay

On the MongoDB, SQL and in-memory sinks a replay rebuilds a materialized read model in a shadow container and promotes it when the replay completes. Until promotion a read by key returns the state from before the replay, and a key that exists only in the rebuilt state reads as missing. The rebuilt state becomes visible for all keys at promotion. Do not treat missing or older data during a replay as a failure; check the projection's state (see [reading and operating](csharp-reading.md)). On MongoDB a read that overlaps the promotion itself can still succeed. When it cannot tell a missing key from a replaced container, it is retried a few times, and only if the promotion still prevents a reliable answer does it fail with an error instead of reporting the instance as missing: retry it after the promotion. A projection that publishes to an event sequence has no shadow container: events it publishes during a replay are readable at once.

## Indexes

```csharp
using Cratis.Chronicle.ReadModels;

[FromEvent<OrderPlaced>]
[CompositeIndex(nameof(CustomerId), nameof(PlacedAt), IsDescending = new[] { false, true })]
public record OrderByCustomer(
    [Key] Guid Id,
    [Index] Guid CustomerId,
    [SetFromContext<OrderPlaced>(nameof(EventContext.Occurred))] DateTimeOffset PlacedAt);
```

- `[Index]` on a member indexes that member; `[Index(IsDescending = true)]` makes it descending. On a child or nested type it indexes the full path.
- `[CompositeIndex(...)]` on the type declares an ordered multi-property index; several are allowed.
- The key is already indexed. Indexes are not uniqueness constraints; uniqueness belongs to an append constraint.
- An invalid declaration (unknown property, repeated property, direction array of the wrong length) fails registration with `InvalidIndexDeclaration`.

## Choose a sink

Materialized read models go to the kernel's default document sink (MongoDB unless the client sets `DefaultSinkTypeId`). To store one read model elsewhere, configure a named sink in the kernel's `sinks` section and put `[Sink("name")]` on the read-model type.

Resolution order: `[Sink]` on the type, then the client's `DefaultSinkName`, then the kernel's `sinks.readModels`, then the kernel storage connection with the client's `DefaultSinkTypeId`. Graphs use `DefaultGraphSinkName`, `sinks.graphs` and `DefaultGraphSinkTypeId` the same way.

```csharp
builder.AddCratisChronicle(configureOptions: options => options.DefaultSinkName = "reporting");
```

- A name the kernel has no configuration for is refused with `UnknownSinkName`. A read model naming a graph sink, or a graph naming a document sink, is refused with `SinkConfigurationIsForAnotherKindOfReadModel`.
- Moving a read model to another sink rebuilds it there through a replay, under the kernel's definition-evolution policy. With a manual policy the new destination stays empty until the recommended replay is run; check it before routing reads there.

To publish state rather than store a document, target a registered event type instead:

```csharp
[EventType, Public] public record ShippingNotice(string Carrier);
public class PublishShippingNotice : IProjectionFor<ShippingNotice>
{
    public void Define(IProjectionBuilderFor<ShippingNotice> builder) => builder.From<OrderShipped>();
}
```

Read the notices from the outbox. For a different destination put `[Cratis.Chronicle.Sinks.PublishTo("notifications")]` on `ShippingNotice`, or select `PublishTo` in explicit event type registration. The event log is not a publication destination. Outbox targets must be public; compliance-bearing target schemas and competing publishers for the same event type and sequence are rejected. Replay can publish again; deleting projected state does not retract an event.
