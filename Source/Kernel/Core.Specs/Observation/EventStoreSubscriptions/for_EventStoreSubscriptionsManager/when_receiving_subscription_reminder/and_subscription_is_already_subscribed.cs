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

public class and_subscription_is_already_subscribed : Specification
{
    const string TargetEventStore = "Lobby";
    const string SourceEventStore = "StudioAdmin";
    const string ReminderName = "event-store-subscription-subscribe:StudioAdmin";

    TestKitSilo _silo;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    IObserverDefinitionsStorage _definitions;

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

        var eventType = new EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", EventTypeGeneration.First);

        _observer = Substitute.For<IObserver>();
        _observer.IsSubscribed().Returns(true);
        _definitions.Get(Arg.Any<ObserverId>()).Returns(ObserverDefinition.Empty with { EventTypes = [eventType] });
        _observer.GetSubscription().Returns(SubscriptionsManagerContext.LiveSubscription(TargetEventStore, [eventType]));
        _observer.IsSubscriptionEstablished().Returns(true);
        _silo.AddProbe(_ => _observer);

        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        var definition = new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new EventStoreName(SourceEventStore),
                [eventType]);
        history.Commit(definition);
        await history.Store.Save(definition);
    }

    async Task Because() => await _manager.ReceiveReminder(ReminderName, default);

    [Fact] void should_not_unsubscribe() => _observer.DidNotReceive().UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>());
    [Fact] Task should_not_unsubscribe_unconditionally() => _observer.DidNotReceive().Unsubscribe();
    [Fact] void should_read_the_event_types_from_the_definition_registry() => _definitions.Received(1).Get(new ObserverId($"{SourceEventStore}->{TargetEventStore}"));
    [Fact] void should_not_ask_for_the_event_types_separately() => _observer.DidNotReceive().GetEventTypes();

    [Fact]
    void should_not_subscribe_again() =>
        _observer.DidNotReceive().Subscribe<IEventStoreSubscriptionObserverSubscriber>(
            Arg.Any<ObserverType>(),
            Arg.Any<EventTypeSet>(),
            Arg.Any<SiloAddress>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(),
            Arg.Any<ObserverFilters?>(),
            true,
            automatic: true);
}
