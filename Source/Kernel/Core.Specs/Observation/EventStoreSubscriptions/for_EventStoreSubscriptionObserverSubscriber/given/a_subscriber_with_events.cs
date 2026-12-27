// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.given;

public class a_subscriber_with_events : Specification
{
    protected TestKitSilo _silo = null!;
    protected IEncryptionKeyStorage _encryptionKeyStorage = null!;
    protected IStorage _storage = null!;
    protected IEventGenerationRelease _generationRelease = null!;
    protected EventStoreSubscriptionObserverSubscriber _subscriber = null!;
    protected IEventSequence _inboxSequence = null!;
    protected AppendedEvent[] _events = null!;
    protected CorrelationId _sharedCorrelation = CorrelationId.New();
    protected Cratis.Chronicle.Namespaces.INamespaceCasing _namespaceCasing;
    protected string _inboxKey;
    protected virtual string SubscriptionId => "subscription";
    protected virtual EventStoreName SourceEventStore => "Admin";
    protected virtual EventStoreNamespaceName SourceNamespace => EventStoreNamespaceName.Default;
    protected Func<EventToAppend, IdempotencyKey, CorrelationId, IdempotentAppendResult> _appendResultFor = (_, _, correlationId) => new(AppendResult.Success(correlationId, 1UL));

    protected Func<IReadOnlyList<IdempotencyKey>, CorrelationId, IdempotentAppendManyResult> _appendManyResultFor = (keys, correlationId) => new(new AppendManyResult { CorrelationId = correlationId, SequenceNumbers = keys.Select((_, index) => (EventSequenceNumber)(uint)index).ToArray() });

    async Task Establish()
    {
        _silo = new();
        _namespaceCasing = _silo.AddNamespaceCasing();
        _storage = Substitute.For<IStorage>();
        _generationRelease = CreateGenerationRelease();

        // The committed definition of the subscription: without one the subscriber fails closed and forwards nothing.
        _storage.GetEventStore("Lobby").EventStoreSubscriptions.Get("subscription").Returns(new Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition(
            "subscription",
            SourceEventStore,
            [new("event-type-1", EventTypeGeneration.First), new("event-type-2", EventTypeGeneration.First), new("event-type-3", EventTypeGeneration.First)]));
        await registered_target_event_types.Register(_storage, "event-type-1", "event-type-2", "event-type-3");
        _silo.AddService(_storage);
        _silo.AddService(_generationRelease);
        _silo.AddService(new JsonSerializerOptions());
        _silo.AddService(Substitute.For<ILogger<EventStoreSubscriptionObserverSubscriber>>());
        _encryptionKeyStorage = Substitute.For<IEncryptionKeyStorage>();
        _encryptionKeyStorage.HasFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>()).Returns(true);
        _silo.AddService(_encryptionKeyStorage);

        _inboxSequence = CreateInbox();
        _silo.AddProbe<IEventSequence>(identity =>
        {
            _inboxKey = identity.ToString();
            return InboxFor(_inboxKey);
        });

        var subscriberKey = new ObserverSubscriberKey(
            new ObserverId($"{SubscriptionId}->Lobby"),
            SourceEventStore,
            SourceNamespace,
            EventSequenceId.Outbox,
            new EventSourceId("partition-1"),
            "127.0.0.1:11111@1");
        _subscriber = await _silo.CreateGrainAsync<EventStoreSubscriptionObserverSubscriber>(subscriberKey.ToString());
        _events = [CreateEvent(42UL, "event-type-1"), CreateEvent(43UL, "event-type-2"), CreateEvent(44UL, "event-type-3")];
    }

    protected virtual IEventSequence InboxFor(string key) => _inboxSequence;

    protected IEventSequence CreateInbox()
    {
        var inbox = Substitute.For<IEventSequence>();
        inbox.AppendForwardedFromSubscription(
            Arg.Any<EventToAppend>(),
            Arg.Any<IdempotencyKey>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Concepts.Identities.Identity>(),
            Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>()).Returns(call => _appendResultFor(call.Arg<EventToAppend>(), call.Arg<IdempotencyKey>(), call.Arg<CorrelationId>()));
        inbox.AppendForwardedBatchFromSubscription(
            Arg.Any<IEnumerable<EventToAppend>>(),
            Arg.Any<IReadOnlyList<IdempotencyKey>>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Concepts.Identities.Identity>()).Returns(call => _appendManyResultFor(call.Arg<IReadOnlyList<IdempotencyKey>>(), call.Arg<CorrelationId>()));
        return inbox;
    }

    protected virtual IEventGenerationRelease CreateGenerationRelease() => Substitute.For<IEventGenerationRelease>();

    protected Task<ObserverSubscriberResult> Forward(Concepts.Observation.ReplayEpoch? replayEpoch = null) =>
        _subscriber.OnNext(new Key("partition", ArrayIndexers.NoIndexers), _events, new ObserverSubscriberContext("Lobby") { ReplayEpoch = replayEpoch });

    protected int BatchAppendCalls() => _inboxSequence.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IEventSequence.AppendForwardedBatchFromSubscription));

    protected void ShareCorrelation() =>
        _events = _events.Select(@event => @event with { Context = @event.Context with { CorrelationId = _sharedCorrelation } }).ToArray();

    protected int AppendCalls() => InboxAppendCalls().Count();

    protected IEnumerable<EventToAppend> ForwardedEvents() => InboxAppendCalls().Select(call => (EventToAppend)call.GetArguments()[0]!);

    protected IEnumerable<IdempotencyKey> ForwardingKeys() => InboxAppendCalls().Select(call => (IdempotencyKey)call.GetArguments()[1]!);

    IEnumerable<ICall> InboxAppendCalls() => _inboxSequence.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(IEventSequence.AppendForwardedFromSubscription));

    protected static AppendedEvent CreateEvent(EventSequenceNumber sequenceNumber, EventTypeId eventTypeId)
    {
        dynamic content = new ExpandoObject();
        content.message = "private-content-marker";
        var context = EventContext.From(
            new EventStoreName("Admin"),
            EventStoreNamespaceName.Default,
            new EventType(eventTypeId, EventTypeGeneration.First),
            EventSourceType.Default,
            new EventSourceId("source-1"),
            EventStreamType.All,
            EventStreamId.Default,
            sequenceNumber,
            CorrelationId.New());

        return new AppendedEvent(context, content);
    }
}
