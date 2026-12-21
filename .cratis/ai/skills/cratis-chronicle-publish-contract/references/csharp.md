<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/csharp.md -->
# Publish a parcel clearance with C#

## Contents

- Declare and publish the contract
- Receive and verify
- Publish only changes to state
- Manage a filtered route explicitly
- Consumers that are not Chronicle stores
- Not supported in this SDK

Names are illustrative. Use `Cratis.Chronicle` in both services; in ASP.NET Core use the Chronicle ASP.NET Core integration (`builder.AddCratisChronicle(...)` before building, `app.UseCratisChronicle()` after). Configure the producer for `dispatch` and consumer for `tracking` on the same kernel, with a matching namespace. Use the scoped `IEventStore` of each host. Share the public record, not the producer's internal events. Examples use `Cratis.Chronicle`, `.Events`, `.EventSequences`, `.Reactors`, `.Projections`, `.Reducers`, `.Registrations`, `.Observation` and `.Sinks` under that namespace.

## Declare and publish the contract

```csharp
// Shared contracts
[EventType("parcel-cleared"), EventStore("dispatch")]
public record ParcelCleared(string Lane);

// Dispatch service only
[EventType]
public record ParcelInspected(string Lane, string InternalNote);
```

Verify visibility and origin in the Workbench Event Types view. `[EventStore]` makes the shared type public in both stores. For a contracts-only assembly, `[assembly: EventStore("dispatch")]` supplies the default origin; a type declaration overrides it. Keep private records out of that assembly. Without origin or `[Public]`, .NET registers the type private. Use `[Public]` alone when visibility, not origin-based routing, is wanted. For plain types configure `options.ExplicitArtifacts.RegisterEventType<ParcelCleared>(e => e.WithId("parcel-cleared").ForEventStore("dispatch"))` before creating the store; `e.Public()` or `e.Private()` sets visibility explicitly. Do not contradict attribute declarations. Foreign ownership alone is not eligibility for an event-target publisher in the receiving store.

Lay the contracts project out by producing slice, one event per file: `<Service>.Contracts/<Slice>/<Event>.cs`, here `Dispatch.Contracts/Clearance/ParcelCleared.cs` in namespace `Dispatch.Contracts.Clearance`. The project references `Cratis.Chronicle` and nothing of the service; the producer and every consumer reference it. Give contract events scalar fields (`string`, `Guid`, `DateTimeOffset`) rather than the producer's concept types, so the contract carries none of its domain model. Declare the store name once, as a constant the assembly attribute and the producer's `options.EventStore` both use. These are three separate files.

`Dispatch.Contracts/DispatchEventStore.cs`:

```csharp
[assembly: EventStore(Dispatch.Contracts.DispatchEventStore.Name)]

namespace Dispatch.Contracts;

public static class DispatchEventStore
{
    public const string Name = "dispatch";
}
```

`Dispatch.Contracts/Clearance/ParcelCleared.cs`:

```csharp
namespace Dispatch.Contracts.Clearance;

[EventType("parcel-cleared")]
public record ParcelCleared(string Lane);
```

The Dispatch service's `Program.cs`:

```csharp
builder.AddCratisChronicle(options => options.EventStore = Dispatch.Contracts.DispatchEventStore.Name);
```

In this layout remove the type-level `[EventStore("dispatch")]` shown on `ParcelCleared` in the first example: it would override the assembly default and repeat the store name as a second literal.

Record the inspection on `producer.EventLog`. Publish once per clearance, not once per distinct lane. Persist a unique publication ID per occurrence before attempting the append; reuse it and identical inputs on retry.

```csharp
var outbox = producer.GetEventSequence(EventSequenceId.Outbox);
var result = await outbox.AppendOnce(parcelId, new ParcelCleared(lane),
    new IdempotencyKey($"clearance:{publicationId:N}"));
if (!result.IsSuccess || result.HasIdempotencyConflicts) return result;
```

A matching retry does not append again; reconcile a conflicting key. Without retry deduplication use `await outbox.Append(parcelId, new ParcelCleared(lane))` and check `IsSuccess`. An event-log append and an outbox append are not one transaction: arrange recovery between them. The outbox rejects private types; the event log rejects public types, including in batches (no partial write). Other sequences don't enforce visibility. Unspecified visibility permits appends with a warning. The outbox browser shows only currently public types, not every raw row.

## Receive and verify

Let the destination discover a reactor for the shared contract. Its handled type contributes to the source subscription's filter and selects `inbox-dispatch`; projections and reducers consuming such contracts can infer that input too. Keep all inferred inputs on an observer from one source. `ITracking` below represents the application's repeat-safe update.

```csharp
public class TrackClearance(ITracking tracking) : IReactor
{
    public Task Cleared(ParcelCleared fact, EventContext context) =>
        tracking.SetLane(context.EventSourceId, fact.Lane);
}
```

When shared types lack origin, `[EventStore("dispatch")]` on the reactor or reducer chooses the external store (naming the connected store itself selects its event log). For a configured reactor source use `options.ExplicitArtifacts.RegisterReactor<TrackClearance>(ReactorRegistrationOptions.FromEventStore(sourceName))`. Never combine an observer source override with an explicit sequence. Local ownership does not select the local outbox: use `[EventSequence("outbox")]` on a reactor reading it.

```csharp
var inbox = consumer.GetEventSequence($"{EventSequenceId.InboxPrefix}dispatch");
var rows = await inbox.GetFromSequenceNumber(EventSequenceNumber.First, parcelId);
var received = rows.Any(row => row.Content is ParcelCleared cleared && cleared.Lane == lane);
```

Poll to a deadline for a fresh parcel in disposable stores; verify its inbox types contain no inspection and the tracking update happened. If empty, check the source outbox first, then namespace, subscription, the type's registration in `tracking` and forwarding progress. Namespace matching ignores case; the subscription does not create a missing source namespace. First delivery starts at retained history; reconnect resumes at the checkpoint. Forwarding preserves source identity, stream route, tags and subject; don't leak inspection details through metadata. Permitted missing subject keys can be copied; blocked keys aren't restored. If a protected value cannot be released for a reason other than recorded erasure, forwarding fails the partition. Fix the cause, then retry the partition. Manage protection of downstream copies separately. Replay the destination observer to repeat handling; replaying the source forwarder can append more inbox rows.

## Publish only changes to state

Instead of the direct append, define **one** event-target projection or reducer in `dispatch`. Map just the approved lane. The previous publication for the key supplies fold state; unchanged state produces nothing, retries of a step do not duplicate it, and replay can append history. Removal cannot retract an event. Compliance-marked target schemas are refused.

```csharp
public class PublishLane : IProjectionFor<ParcelCleared>
{
    public void Define(IProjectionBuilderFor<ParcelCleared> builder) => builder
        .From<ParcelInspected>(from => from.Set(p => p.Lane).To(i => i.Lane));
}
```

For a code-based fold use `class FoldLane : IReducerFor<ParcelCleared>` with `public ParcelCleared On(ParcelInspected inspection, ParcelCleared? current) => new(inspection.Lane);`. Neither requires a sink declaration. Only for output other than cross-store publication, put `[PublishTo("clearance-feed")]` on the **target** or configure `e.PublishTo("clearance-feed")`. It does not grant public eligibility. The default output is the outbox; the event log is not an allowed override.

The client validates an event target when it registers it. The kernel refuses a competing publisher at registration, and a compliance-bearing target later, when it first sets up publishing for it:

| Exception | Cause | Fix |
| --- | --- | --- |
| `PrivateEventTypeCannotBePublishedToOutbox` (client) | The target goes to the outbox but is not public for the connected store | Put `[Public]` on the target, or declare it with `[EventStore("dispatch")]` on the type or its contracts assembly |
| `EventLogIsNotAPublicationTarget` (client) | The target's `PublishTo` names the event log | Remove the override to use the outbox, or name another sequence |
| `EventPublisherConflict` (kernel, at registration) | A second projection or reducer publishes the same event type ID to the same sequence; the generation makes no difference | Keep one publisher; give an independent fold its own target type or destination |
| `EventSequenceTargetCarriesCompliance` (kernel, after registration succeeded) | The target's schema carries compliance metadata such as `[PII]` | Publish a target without protected members; never strip the marker to get past the refusal |

## Manage a filtered route explicitly

To filter implicit forwarding by audience only, name the receiver's audiences per source store in `ChronicleOptions.Audiences` (configuration `Cratis:Chronicle:Audiences:dispatch` = `["tracking"]`); an event without an audience then never matches, and an unnamed store stays unfiltered. Use this **instead of** implicit forwarding when independent identity, other tag filtering or fixed generations are required. Put `[EventSequence("inbox-dispatch")]` on the consuming reactor, not `[EventStore]`. On producer append, surround the write with `using var audience = EventTags.Audience("tracking");` and `using var region = EventTags.Scope("region", "north");` (keep retry metadata identical). Alternatively a `[property: Audience]` string contract property supplies its audience value. To pass the tags on the call rather than ambiently, use `outbox.AppendWithNamedTags(parcelId, fact, [new NamedTag("region", "north")])`, or `AppendOnceWithNamedTags` with the idempotency key before the tags.

```csharp
await consumer.Subscriptions.Subscribe("tracking-clearances", "dispatch", b => b
    .WithEventType<ParcelCleared>()
    .WithGenerationDelivery(EventGenerationDelivery.Pinned)
    .ForAudience("tracking")
    .WithNamedTag("region", "north").WithNamedTag("region", "west"));
var definitions = await consumer.Subscriptions.GetAll();
var route = definitions.Single(d => d.Id == "tracking-clearances");
```

Inspect `SourceEventStore`, `EventTypes`, `GenerationDelivery`, `EventTypePins` and `NamedTags`. Tags narrow type selection: either region matches, but the `audience` tag must also match. Omit tag calls to accept all selected events. A compatibility-delivery subscription is added even before it listens: before publishing events it must receive, require `await consumer.Subscriptions.WaitUntilReady("tracking-clearances", timeout)` to return `Ready` (`NotReady` after the wait; `Unknown` from an older kernel, not ready). Stable ID + same definition is safe at startup; changing it updates future forwarding, not previously skipped or delivered rows. On retirement `await consumer.Subscriptions.Unsubscribe("tracking-clearances");` stops delivery without deleting history or resetting progress.

`WithEventType("parcel-cleared")` selects by ID; `WithEventType("parcel-cleared", 1)` declares its generation. No explicit types expands to known registered IDs when built, not future discoveries. Compatibility (default) delivers the source generation if `tracking` registers it or migrates down to the highest compatible target generation. A type `tracking` has not registered skips that selection, but with persistent storage its inbox append fails and the partition retries until the type is registered there; keeping the shared contract in the consumer's discovered assemblies registers it. Missing compatibility or migration for a registered type parks its partition. Pinned delivery uses the same generation for live, catch-up and replay: register it on both sides. The generic call declares its CLR type's generation; an ID alone must resolve uniquely. Empty, unresolved or conflicting pins fail registration; fix schemas/migrations before recovering parked delivery.

## Consumers that are not Chronicle stores

- [Webhooks and external services](csharp-integrations.md): deliver events to an HTTP receiver, verify signed deliveries, and name endpoints the kernel may call.

## Not supported in this SDK

- Discoverable standalone named subscription definitions: use the destination's startup `Subscribe` call, or implicit routing if observer discovery should own the feed. Do not register both.
