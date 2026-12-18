// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class and_the_observer_holds_stale_event_types : Specification
{
    const string TargetEventStore = "Lobby";
    const string SourceEventStore = "StudioAdmin";
    const string ReminderName = "event-store-subscription-subscribe:StudioAdmin";

    TestKitSilo _silo;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    IObserverDefinitionsStorage _definitions;
    EventType _eventType;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        var storage = _silo.AddEventStoreStorage();
        _definitions = _silo.AddObserverDefinitions(storage);

        var history = _silo.AddCommittedSubscriptions(storage, TargetEventStore);

        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        _silo.AddService(localSiloDetails);

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([EventStoreNamespaceName.Default]);
        _silo.AddProbe(_ => namespaces);

        _eventType = new EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", EventTypeGeneration.First);

        _observer = Substitute.For<IObserver>();
        _observer.IsSubscribed().Returns(true);
        var staleEventType = new EventType("0b3a0b0e-3a1f-4c7d-9d4a-5f1a7e9c2b11", EventTypeGeneration.First);
        _definitions.Get(Arg.Any<ObserverId>()).Returns(ObserverDefinition.Empty with { EventTypes = [staleEventType] });
        _observer.GetSubscription().Returns(SubscriptionsManagerContext.LiveSubscription(TargetEventStore, [staleEventType]));
        _observer.IsSubscriptionEstablished().Returns(true);
        _silo.AddProbe(_ => _observer);

        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        var definition = new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new EventStoreName(SourceEventStore),
                [_eventType]);
        history.Commit(definition);
        await history.Store.Save(definition);
    }

    async Task Because() => await _manager.ReceiveReminder(ReminderName, default);

    [Fact]
    void should_subscribe_with_the_current_event_types() =>
        _observer.Received(1).Subscribe<IEventStoreSubscriptionObserverSubscriber>(
            ObserverType.External,
            Arg.Is<EventTypeSet>(eventTypes => eventTypes.SequenceEqual(new[] { _eventType })),
            Arg.Any<SiloAddress>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(),
            Arg.Any<ObserverFilters?>(),
            true,
            automatic: true);
}
