// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_source_event_store_is_added;

public class and_subscriptions_are_waiting_for_it : Specification
{
    const string TargetEventStore = "Lobby";
    const string SourceEventStore = "StudioAdmin";
    const string OtherSubscription = "another-source";
    const string OtherSourceEventStore = "Other";

    CommittedSubscriptionEvents _history;
    int _readsBefore;
    TestKitSilo _silo;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    INamespaces _namespaces;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        var storage = _silo.AddEventStoreStorage();
        _silo.AddObserverDefinitions(storage);
        _history = _silo.AddCommittedSubscriptions(storage, TargetEventStore);

        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        _silo.AddService(localSiloDetails);

        _namespaces = Substitute.For<INamespaces>();
        _namespaces.GetAll().Returns([EventStoreNamespaceName.Default]);
        _silo.AddProbe(_ => _namespaces);

        _observer = Substitute.For<IObserver>();
        _observer.IsSubscribed().Returns(false);
        _observer.IsSubscriptionEstablished().Returns(true);
        _silo.AddProbe(_ => _observer);

        _history.Commit(
            new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new EventStoreName(SourceEventStore),
                [new EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", EventTypeGeneration.First)]));

        _history.Commit(new EventStoreSubscriptionDefinition(
            OtherSubscription,
            OtherSourceEventStore,
            [new EventType("f0034052-e036-4b1b-9fd1-1aaf8f8d4eb4", EventTypeGeneration.First)]));
        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        // A source-wide sweep across both stores would fold the removal and delete the unrelated definition.
        _history.Commit(new(OtherSubscription), new EventStoreSubscriptionRemoved());
        _readsBefore = _history.HistoryReadScopes.Count();
        _observer.ClearReceivedCalls();
        _namespaces.HasEveryNamespace();
    }

    async Task Because() => await _manager.SourceEventStoreAdded(new EventStoreName(SourceEventStore));

    [Fact] void should_only_read_the_history_for_the_added_source() =>
        _history.HistoryReadScopes.Skip(_readsBefore).ShouldContainOnly(new EventSourceId(SourceEventStore));

    [Fact] async Task should_leave_the_definition_from_the_other_source_published() =>
        (await _history.Store.Get(new(OtherSubscription)))!.SourceEventStore.Value.ShouldEqual(OtherSourceEventStore);

    [Fact]
    void should_subscribe_only_matching_pending_subscriptions() =>
        _observer.Received(1).Subscribe<IEventStoreSubscriptionObserverSubscriber>(
            ObserverType.External,
            Arg.Any<EventTypeSet>(),
            Arg.Any<SiloAddress>(),
            Arg.Is<object?>(metadata => metadata is string && (string)metadata == TargetEventStore),
            Arg.Any<bool>(),
            Arg.Any<ObserverFilters?>(),
            true,
            automatic: true);
}
