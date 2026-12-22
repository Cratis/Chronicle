<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/csharp.md -->
# Handle a committed event in C#

## Contents

- One handler per event type
- Configure the subscription
- Event context
- Register without discovery
- Replay and returned work
- Common mistakes

Reference `Cratis.Chronicle` in the connected backend. Write handlers as public instance methods on a concrete `IReactor` in a discovered assembly, with a registered event type as the first parameter. Names below are illustrative. Register application dependencies such as `services.AddScoped<ICarrier, Carrier>();` in the host; Chronicle discovers the reactor, not the carrier's receipt protocol.

```csharp
using System.Threading.Tasks;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reactors;

[EventType]
public record ParcelDispatched(string TrackingNumber, string DepotId);

public interface ICarrier
{
    Task Notify(string trackingNumber, IdempotencyKey key);
}

[Reactor("carrier-notice")]
[StartAtTail]
public class CarrierNotice(ICarrier carrier) : IReactor
{
    [OnceOnly]
    public Task Notify(ParcelDispatched fact, ReactorDelivery delivery) =>
        carrier.Notify(fact.TrackingNumber, delivery.IdempotencyKeyFor("notify"));
}
```

The receiver must atomically deduplicate the supplied `IdempotencyKey` with issuing the notice. Return its task: throwing reports failure; swallowing the exception acknowledges unfinished work. `delivery.Id` identifies the delivery across retries and replay. Name each independent operation separately. Don't use the parcel ID: two dispatches of the same parcel are distinct.

Wait for `eventStore.Reactors.WaitTillSubscribed<CarrierNotice>()`, append a dispatch, and check for one notice. Interrupt acknowledgment after acceptance; redelivery must send the same key and leave one notice. If none arrives check registration, store, namespace, sequence, filters and failed partitions. `[StartAtTail]` skips existing history on first registration only; restart resumes progress. Without it, initial catch-up is normal.

## One handler per event type

The client binds one handler per event type, and separately one `[Replay]` handler. Every instance method, public or not, whose first parameter is that event type and that returns `void`, any `Task` (including `Task<T>`) or a claimed result is a candidate; the winner is public before non-public, then more parameters, then ordinal method name. Static methods are never candidates. A helper taking the event first can therefore silently replace the real handler: the handler never runs, and a helper returning a value no side-effect handler claims (e.g. `Task<string>`) fails the partition with `UnhandledReactorReturnValue`. Making the helper private is not enough: it still wins whenever no higher-priority method matches, for example after the handler is renamed or its signature changes. Keep helpers out of dispatch by passing the fields they need instead of the event, making them static, or moving them to a separate service.

## Configure the subscription

- `[Reactor("carrier-notice")]` pins the checkpoint identity; otherwise the full CLR type name is used. When renaming, retain the original ID.
- Default input is the event log. `[EventLog]`, `[EventSequence("dispatch")]` or `[Reactor("carrier-notice", "dispatch")]` explicitly select a sequence.
- Cross-store facts arrive in the local `inbox-<source store>` sequence, and only facts the producer appended to its outbox; its event log is never forwarded (see `cratis-chronicle-publish-contract` where installed). Choose one route per source; observe one source store per reactor:
  - Implicit (default): `[EventStore("shipping")]` on the reactor, `options.ExplicitArtifacts.RegisterReactor<CarrierNotice>(ReactorRegistrationOptions.FromEventStore("shipping"))`, or a source store inferred from the handled types' `[EventStore]` event or assembly metadata. The reactor reads `inbox-shipping`, and startup registers the forwarding subscription for the handled types under the ID `shipping`. Do not also call `Subscriptions.Subscribe` for that source: a subscription under another ID forwards its own copies into the same inbox.
  - Naming the connected store itself in `[EventStore]` selects the local event log, not `inbox-<own store>`. A reactor moving off its own inbox starts at the event-log tail in each namespace; `StartAtTail` does not move it. Upgrade every kernel node before the clients: an older kernel makes the reactor process the whole event log once.
  - Explicit: an explicit sequence such as `[EventSequence("inbox-shipping")]` suppresses both inference and provisioning. Then register exactly one subscription with a stable ID at startup: `await eventStore.Subscriptions.Subscribe("shipping-notices", "shipping", b => b.WithEventType<ParcelDispatched>());`. Repeating an identical registration is safe.
  - Never combine `[EventStore]`/`FromEventStore` with an explicit sequence; registration refuses it.
- `options.EventGenerationDelivery = EventGenerationDelivery.Pinned` requests the declared generation rather than compatibility delivery; this is a client option, not a handler attribute.
- `[Tag("shipping", "operations")]` or `[Tags("shipping", "operations")]` labels the reactor for inspection. Repeat `[FilterEventsByTag("urgent")]` with different values for an any-tag input filter. `[EventSourceType("parcel")]` and `[EventStreamType("dispatch")]` further restrict delivery by append metadata; these restrictions intersect. To filter by a declared route instead, `[FromEventSource<Parcel>("Dispatch")]` (`Cratis.Chronicle.EventSources`) sets both from an `IEventSource` definition and one stream it declares; explicit `[EventSourceType]`/`[EventStreamType]` may only repeat those values. An unregistered source or undeclared stream fails registration. `[EventStreamId("notifications")]` routes outputs, not inputs.
- Prefer constructor injection for infrastructure. Handler parameters can also receive services, `EventContext` (e.g. `context.EventSourceId`, `context.SequenceNumber`; all members under Event context below), `ReactorDelivery`, or related read models. By default every read-model parameter is loaded with the event's `EventSourceId` as its key, so `Task Notify(ParcelDispatched fact, Depot depot)` looks `Depot` up by the parcel's source ID. The lookup uses only that key value: for a model keyed by something else you get whatever is stored under that value; a materialized model returns null when its sink has no row for it. A stream-scoped model (`[EventStream<TSource>("stream")]`) refuses key-only lookup, so read it with `IReadModels.GetInstanceById<T>(eventSourceId, eventStreamId)` instead of a parameter. To use another key implement `ICanResolveReadModelKey` on the reactor. `Resolve` runs for each read-model parameter and receives the fact and context but not the parameter type, so handle every event the reactor observes: `public ReadModelKey Resolve(object fact, EventContext context) => fact switch { ParcelDispatched dispatched => dispatched.DepotId, _ => (ReadModelKey)context.EventSourceId };`. All read-model parameters of one handler get the same key; read a differently keyed model with `IReadModels.GetInstanceById<T>(key)`. A materialized read model is read from its sink and may not yet include the event being handled; don't treat it as part of the triggering fact. Avoid mutable fields across events.
- For tracing, implement `IReactorMiddleware.BeforeInvoke(EventContext, object)` and `AfterInvoke(EventContext, object)` returning `Task`; override the overloads with leading `ReactorId` when tagging spans by observer. Middleware surrounds individual invocations, not a cross-partition transaction.

## Event context

`EventContext` (`Cratis.Chronicle.Events`) describes the delivered event. Take it as a handler parameter and read these values from it; do not copy them into the event payload.

| Member | Carries |
| --- | --- |
| `EventType` | The event type: its `Id` and the `Generation` of the payload the handler receives. Under compatibility delivery this is the generation the handler declares, which can differ from the one the event was appended in. |
| `AppendedGeneration` | The generation the event was appended in, whichever generation is delivered; `null` when unknown. |
| `EventSourceType`, `EventSourceId` | The type and identity of the event source. |
| `EventSource` | The name of the event source definition the event was appended through; `EventSourceName.NotSet` when it was appended without one. |
| `EventStreamType`, `EventStreamId` | The stream within the event source. |
| `SequenceNumber` | The event's position in its event sequence. |
| `Occurred` | When the event occurred (`DateTimeOffset`). |
| `EventStore`, `Namespace` | The event store and namespace the event belongs to. |
| `CorrelationId` | The correlation the event was appended under. Not a delivery receipt: use `ReactorDelivery`. |
| `Causation` | The chain of causes that led to the event. |
| `CausedBy` | The identity that caused the event. |
| `Tags`, `NamedTags` | The plain tags and the named tags on the event. |
| `Subject`, `SubjectIsEventSourceId` | The compliance subject, which defaults to the event source ID when the event was appended without an explicit subject. `SubjectIsEventSourceId` is `true` when the two are equal. |
| `CompensationFor` | The sequence number of the event this one compensates for; `null` when it is not a compensation. |
| `Hash` | A hash Chronicle stored for the event. It does not change with the delivered generation, so do not compare it with a hash of the payload the handler receives. |
| `ErasedProperties` | Always empty in a reactor delivery: only an explicit erased-path read of an event sequence fills it. Do not use it in a handler to decide whether content was erased. |
| `ObservationState` | Delivery state set by Chronicle. Do not branch on it; use `[Replay]` and `[OnceOnly]` (see Replay and returned work). |

## Register without discovery

For explicitly selected artifacts use `options.ExplicitArtifacts.RegisterReactor<CarrierNotice>()` (or the `Type` overload). Discovery never finds a class that does not implement `IReactor` by its method signatures; nominate it this way or register it in manual startup with `Register(typeof(CarrierNotice))` below. In manual startup `await reactors.Discover(); await reactors.Register();` discovers then registers all; `Register<CarrierNotice>()` or `Register(typeof(CarrierNotice))` registers one. Do not repeat the host's automatic registration.

```csharp
var reactors = eventStore.Reactors;
var definition = reactors.Define("dispatch-metrics", b => b
    .On<ParcelDispatched>((fact, context) => metrics.Record(context.SequenceNumber)));
await reactors.Register(definition);
```

Alternatively pass `(id, builderAction)` directly to `Register` at runtime or `ExplicitArtifacts.RegisterReactor` at startup. `On<TEvent>` accepts sync or task handlers, with or without context. `Subscribe((object fact, EventContext context) => ...)` handles all known event types (snapshot at definition time), sync or async. Use `OnEventSequence(sequenceId)` or `NotReplayable()` on the builder if needed.

For runtime schemas use `await reactors.Register(id, b => b.WithEventType(eventType), (entry, token) => sink.Write(entry.Content, entry.Context, token));`. Repeat `WithEventType` for additional types; the raw builder also offers `OnEventSequence` and `NotReplayable`. `ReactorEvent` exposes JSON `Content`, `Context` and `GenerationalContent`. Call `reactors.Unregister(id)` when finished.

## Replay and returned work

`[OnceOnly]` on the reactor excludes the whole observer from replay; on a method it skips that method during replay. Neither prevents retry. To substitute replay behavior, add e.g. `[Replay] public Task Rebuild(ParcelDispatched fact) => cache.Restore(fact);`. A replay method may also bind a type without a live handler. Otherwise ordinary replayable handlers run. For lifecycle callbacks implement `ICanBeNotifiedWhenReplay` (`Task BeginReplay()`, `Task EndReplay()`) or `ICanBeNotifiedWhenPartitionReplayed` (`Task BeginReplayPartition(Partition partition)`, `Task EndReplayPartition(Partition partition)`). Only reactor classes receive these: a reactor defined with the builder or registered with a delegate gets none. Each notification runs in its own dependency scope. By default it also gets a new reactor instance, so a field set in `BeginReplay` is visible neither to the handlers nor to `EndReplay`; a reactor registered in the container as a singleton is the same instance each time. Do not rely on reactor fields either way: keep such state in a singleton service, or in storage outside the process when it must survive a restart or span instances.

See [Returned events and command outcomes](csharp-outputs.md) for derived facts, routing, guarded appends and custom return values. If the activation is not domain history, [record an occurrence](csharp-occurrences.md) instead. See [Pages and recovery](csharp-pages.md) for batch processing, capacity, waits, repair, starting and awaiting a replay, and view-change reactions.

## Common mistakes

- Return or await the receiver’s task; starting it and returning acknowledges too soon.
- Do not rely on `[OnceOnly]` for deduplication: a failed delivery can retry outside replay.
