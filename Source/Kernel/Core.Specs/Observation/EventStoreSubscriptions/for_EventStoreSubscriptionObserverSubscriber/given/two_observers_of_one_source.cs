// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.for_EventSequence.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.given;

/// <summary>
/// Observers keyed by the registered and the written name of one source, forwarding into the same real event sequence.
/// </summary>
public class two_observers_of_one_source : an_event_sequence_with_idempotency_keys
{
    protected readonly List<string> _inboxKeys = [];
    protected EventStoreSubscriptionObserverSubscriber _registeredNameObserver;
    protected EventStoreSubscriptionObserverSubscriber _writtenNameObserver;
    protected ObserverSubscriberResult _registeredNameResult;
    protected ObserverSubscriberResult _writtenNameResult;
    AppendedEvent _event;

    async Task Establish()
    {
        _publications.TryGetPublications(Arg.Any<IEnumerable<string>>()).Returns(call => _log.TryGetPublications(call.Arg<IEnumerable<string>>()));
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(call => _log.AppendManyWithIdentities(call.Arg<IEnumerable<EventToAppendToStorage>>()));
        dynamic content = new ExpandoObject();
        content.message = "forwarded";
        _event = new AppendedEvent(
            EventContext.From("Orders", EventStoreNamespaceName.Default, _eventType, EventSourceType.Default, _eventSourceId, EventStreamType.All, EventStreamId.Default, 42UL, CorrelationId.New()),
            content);
        _registeredNameObserver = await ObserverOf("Orders");
        _writtenNameObserver = await ObserverOf("orders");
    }

    protected Task<ObserverSubscriberResult> ForwardThrough(EventStoreSubscriptionObserverSubscriber observer) =>
        observer.OnNext(new Key("partition", ArrayIndexers.NoIndexers), [_event], new ObserverSubscriberContext("Lobby"));

    async Task<EventStoreSubscriptionObserverSubscriber> ObserverOf(EventStoreName source)
    {
        var silo = new TestKitSilo();
        silo.AddNamespaceCasing();
        var storage = Substitute.For<IStorage>();
        storage.GetEventStores().Returns(["Orders", "Lobby"]);
        await registered_target_event_types.Register(storage, _eventType.Id);
        var history = new CommittedSubscriptionEvents(storage.GetEventStore("Lobby"), "Lobby");
        await history.Store.Save(new EventStoreSubscriptionDefinition("subscription", "orders", [_eventType]));
        silo.AddService(history.Serializer);
        silo.AddService(storage);
        silo.AddService(Substitute.For<IEventGenerationRelease>());
        silo.AddService(new JsonSerializerOptions());
        silo.AddService(Substitute.For<ILogger<EventStoreSubscriptionObserverSubscriber>>());
        var keys = Substitute.For<IEncryptionKeyStorage>();
        keys.HasFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>()).Returns(true);
        silo.AddService(keys);
        silo.AddProbe<IEventSequence>(identity =>
        {
            var inbox = Substitute.For<IEventSequence>();
            inbox.AppendForwardedFromSubscription(default!, default!, default!, default!, default!, default!).ReturnsForAnyArgs(call =>
            {
                _inboxKeys.Add(identity.ToString());
                return _eventSequence.AppendForwardedFromSubscription(call.ArgAt<EventToAppend>(0), call.ArgAt<IdempotencyKey>(1), call.ArgAt<CorrelationId>(2), call.ArgAt<IEnumerable<Concepts.Auditing.Causation>>(3), call.ArgAt<Concepts.Identities.Identity>(4), call.ArgAt<Concepts.EventSequences.Concurrency.ConcurrencyScope>(5));
            });
            return inbox;
        });
        var key = new ObserverSubscriberKey(new ObserverId("subscription->Lobby"), source, EventStoreNamespaceName.Default, EventSequenceId.Outbox, _eventSourceId, "127.0.0.1:11111@1");
        return await silo.CreateGrainAsync<EventStoreSubscriptionObserverSubscriber>(key.ToString());
    }
}
