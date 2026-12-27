<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/references/csharp.md -->
# Evolve an event in C#

## Declare an adjacent pair

Reference `Cratis.Chronicle` in the backend project. Keep the payloads and migration in the feature's discovered assembly. Names are illustrative. Suppose every historical route used exactly two slash-separated components, and every parcel was routed by rail. Preserve the deployed ID even if you rename the CLR type: the default ID is its simple name and the first generation is 1.

```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Migrations;

[EventType("parcel-routed", 2)]
public record ParcelRouted(string Region, string Depot, string Service, string State, string Mode);

[EventTypeGenerationFor<ParcelRouted>(1)]
public record ParcelRoutedV1(string Lane, string Tier, string State);

public class ParcelRoutingMigration : EventTypeMigration<ParcelRouted, ParcelRoutedV1>
{
    public override void Upcast(IEventMigrationBuilder<ParcelRouted, ParcelRoutedV1> b) =>
        b.Properties(p => p
            .Split(t => t.Region, s => s.Lane, "/", SplitPartIndex.First)
            .Split(t => t.Depot, s => s.Lane, "/", SplitPartIndex.Second)
            .RenamedFrom(t => t.Service, s => s.Tier)
            .DefaultValue(t => t.Mode, "rail"));

    public override void Downcast(IEventMigrationBuilder<ParcelRoutedV1, ParcelRouted> b) =>
        b.Properties(p => p
            .Combine(t => t.Lane, "/", s => s.Region, s => s.Depot)
            .RenamedFrom(t => t.Tier, s => s.Service));

    public override void MapValues(IEventValueMapBuilder<ParcelRouted, ParcelRoutedV1> b) =>
        b.For(current => current.State, previous => previous.State,
            m => m.Map("Q", "queued").Map("D", "dispatched"));
}
```

Do not combine the historical marker with `[EventType]`. For a third shape, point both historical markers at the current event type and keep one recipe per adjacent pair. A nullable event property raises analyzer warning CHR0012 (a build failure under warnings-as-errors), so do not add `string? Note` as the compatible path; record an optional fact as a separate event.

To add a property without a new generation, give it a default that is true of every event already stored:

```csharp
[EventType]
public record ParcelWeighed(decimal Kilograms, string Scale = "depot");
```

- On a positional record use the parameter default. The client reads a property initializer only when it can create the event without arguments, so on a record with a required parameter an initializer supplies nothing and a new `string` is refused.
- The default must be deterministic. A `Guid.NewGuid()` or `DateTimeOffset.UtcNow` initializer proposes a new value at every start, and a changed default is breaking.
- A value type without a default gets its type default, such as `0` or `false`, recorded and frozen. State the intended value instead of relying on it.
- A new `[PII]` or `[Encrypted]` property cannot have a default. Use a new generation when the property is not nullable.

Use a new generation whose upcast supplies a truthful `DefaultValue` when no single default is true of the stored events.

## Choose a property operation

- Each directional operation takes the **target first**. Unchanged paths pass through; use an empty override body if nothing changes in that direction. `RenamedFrom` reads a source property, including a nested selector such as `s => s.Address.Zone`. Paths follow serialized member names, including `[JsonPropertyName]` overrides.
- `Split` takes a separator and zero-based part; `PropertySeparator.Space` is available for a single space. An integer such as `2` selects the third part. `Combine` joins sources in argument order. Reject or explicitly account for historic data with missing, extra or embedded separators.
- `DefaultValue` writes a constant, not a computed value or a schema default. For a new member of every existing collection element, use `p.DefaultValue(t => t.Stops.Select(stop => stop.Mode), "rail")` with `System.Linq`. Do not use a null constant: the builder inspects the value's runtime type. Test the serialized form of concepts and complex literals.
- For different forward and reverse tables, replace the paired `MapValues` override with directional calls inside `Properties`: `p.MapValues(t => t.State, s => s.State, m => m.Map("Q", "queued"))` on upcast, and `p.MapValues(t => t.State, s => s.State, m => m.Map("queued", "Q"))` on downcast. In a paired table, `For` takes current then previous selectors but `Map` takes previous then current values. First match wins; unmapped values pass through. Test absent separately from explicit null. Many-to-one pairs cannot recover the original value on reverse lookup: the first pair declared for a current value supplies the previous value. Map the literal JSON value the migration reads. Enum values in a map are always written as their underlying numbers, which matches payloads under the default client serializer, so pass enum members. Keep enum properties of migrated events on that numeric serialization: if names are stored as strings, the migration sees names in some paths and numbers in others, because Chronicle converts recognized names to numbers for integer-enum properties during pinned delivery migration and for protected (for example PII) values.

## Register and validate

With default `AutoDiscoverAndRegister`, the attributed records and discovered migration need no additional registration. To opt into strict chain checks on the development kernel, set `options.EnableEventTypeGenerationValidation = true` on `ChronicleOptions`. This defaults to false; production always enforces chain validation. Successful registration does not establish that a conversion preserves meaning.

If the application owns registrations explicitly, configure `ChronicleOptions` **before creating the store**, retaining discovery/registration. For example, instead of the attributed endpoints, register plain records with the deployed identities:

```csharp
options.ExplicitArtifacts
    .RegisterEventType<ParcelRouted>(e => e.WithId("parcel-routed").Generation(2))
    .RegisterEventType<ParcelRoutedV1>(e => e.WithId("parcel-routed"))
    .RegisterMigration<ParcelRoutingMigration>();
```

For this variant change the migration class header to `public class ParcelRoutingMigration(IEventTypes registry) : EventTypeMigration<ParcelRouted, ParcelRoutedV1>(registry)`. The parameterless base resolves attribute identities, not store aliases. Alternatively explicitly register a plain class with the same public instance `void Upcast`, `Downcast` and optional `MapValues` signatures, without `override`. Do not overload these roles or make them async.

## Diagnostics and startup failures

- **CHR0012** (warning): nullable property on an event type; see above.
- **CHR0037** (warning): the two types of a migration do not resolve to the same event type ID one generation apart, or the historical marker does not reference the migration's upgrade type. The migration would never apply.
- **CHR0049** (error): `[EventTypeGenerationFor<T>]` references a type that is not itself marked `[EventType]`, including another historical marker.
- **CHR0050** (error): one type carries both `[EventType]` and `[EventTypeGenerationFor<T>]`.
- **CHR0084** (error): an event type at generation 2 or higher lacks a migration for one of the steps from 1 up to its generation. Add the missing migration and historical shape; do not lower the generation unless it has never been deployed.
- Constructing an `EventTypeMigration<TUpgrade, TPrevious>` throws `MigrationGenerationsMustShareEventTypeId` when the two types resolve to different IDs, and `InvalidMigrationGenerationGap` when the upgrade is not exactly one generation above the previous. Two migration classes for one step throw `MultipleMigratorsForSameEventTypeGeneration` at discovery.
- The kernel rejects registration (surfaced as an RPC failure at connect) with `MissingEventTypeMigrators`, `MissingFirstGenerationForEventType`, `MissingMigrationForEventTypeGeneration`, `InvalidMigrationPropertyForEventType` (a mapped path is not in that generation's schema) or `EventTypeSchemaChanged` (an incompatible edit to an already-registered generation).

## Verify delivery

- Upcast `("west/42", "express", "Q")` and assert `("west", "42", "express", "queued", "rail")`; append that current payload and assert the old reader sees the original three values. Keep constraints on their corresponding paths. For personal data, retain `[property: PII]` (`Cratis.Chronicle.Compliance.GDPR`) on both old and renamed record parameters. Test release for the original subject, not just equality of unprotected fields.
- Registration starts an add-only backfill job in each namespace, over every event sequence; older kernels cover only the default namespace's event log. Check an old stored event in each scope your readers use. Reading a transiently derived representation does not prove it was persisted.
- Compatibility delivery (default) is not a pin. Set `options.EventGenerationDelivery = EventGenerationDelivery.Pinned` (`Cratis.Chronicle.Observation`) for pinned delivery. Declare exactly one generation per event ID for that observer: a pinned reactor, reducer, projection or subscription that names two generations of one ID is refused with `MultipleGenerationsOfEventTypeInObserver`. To consume two generations, use two observers. For explicit event-store subscriptions use `subscription.WithGenerationDelivery(EventGenerationDelivery.Pinned).WithEventType("parcel-routed", 1)`; webhook definition builders also accept `WithGenerationDelivery`. Verify the actual generation and business values on live and catch-up delivery.
- The client-wide option pins reactors, reducers and typed materialized projections; a projection pins the generation each `From`, join, child, key and removal clause names, one generation per event ID across all clauses. It does not pin subscriptions, webhooks, or immediate, passive or wildcard projections. In a handler, `EventContext.EventType.Generation` is the delivered generation and `EventContext.AppendedGeneration` the original one (null when unknown). A delivery migrated to the pin at delivery time has `EventContext.Hash == EventHash.NotSet` (`Cratis.Chronicle.Events`). This happens when the pinned generation is not stored yet, or when a revised event's latest revision is at another generation, even if the original pinned representation is stored. Otherwise the delivery carries the hash stored for the selected representation, if one was recorded. Do not deduplicate retries on the hash. For reactor side-effect receipts, declare a `ReactorDelivery` handler parameter (`Cratis.Chronicle.Reactors`) and key on its `Id`; it is the same on retry and replay, so do not use that receipt to skip rebuilding state. A revision keeps the sequence number and requests a replay only for affected observers marked replayable. A pin that is unregistered or unreachable by migration fails with `PinnedEventTypeGenerationUnavailable`. Changing a pin or delivery mode does not replay; request a replay to rebuild prior state.
- The kernel checks pins again when a client observer, subscription or webhook is registered, and refuses it with: `ObserverPinsMultipleGenerationsOfEventType` (two generations of one ID; use two observers), `EventTypeGenerationNotRegisteredForObserver` (the exact pinned generation is not registered; register the generation and its migration first) or `EventGenerationDeliveryNotSupported` (pinned delivery asked of an observer that cannot provide it, such as a projection over all events or a graph projection; use compatibility delivery there).
- A pinned event store subscription must name at least one pin, or it is refused with `EventStoreSubscriptionHasNoGenerationPins`, and each pinned generation must be registered in both the source and the target store. If a generation becomes unavailable during delivery, the failure is `EventStoreSubscriptionGenerationUnavailable` and the partition is parked: register the generation in both stores, then retry the partition.
- `ReactorScenario` and `ReadModelScenario` exercise the handler with the type you feed them; they do not emulate kernel generation selection, migration or protected-value release. Prove pinned delivery with a real client against a kernel.

## Not supported in this SDK

- Arbitrary C# callbacks executed per stored event by the kernel: builders register declarations. Use the available property operations; if they cannot represent the historical fact truthfully, stop and reconsider the contract.
- Repairing already-derived copies by re-registering a recipe: follow the skill's authorized repair of stored history only for an approved correction. Do not rewrite history to roll back a reader.
