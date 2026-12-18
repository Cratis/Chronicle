// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_waiting_until_subscribed;

public class and_subscription_is_ready : Specification
{
    const string TargetEventStore = "Lobby";
    const string SourceEventStore = "StudioAdmin";

    TestKitSilo _silo;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    Exception _error;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        var storage = _silo.AddEventStoreStorage();
        _silo.AddObserverDefinitions(storage);

        var history = _silo.AddCommittedSubscriptions(storage, TargetEventStore);

        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        _silo.AddService(localSiloDetails);

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([EventStoreNamespaceName.Default]);
        _silo.AddProbe(_ => namespaces);

        _observer = Substitute.For<IObserver>();
        _observer.IsSubscriptionEstablished().Returns(false, false, true);
        _silo.AddProbe(_ => _observer);

        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        var definition = new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new EventStoreName(SourceEventStore),
                [new EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", EventTypeGeneration.First)]);
        _observer.GetSubscription().Returns(SubscriptionsManagerContext.LiveSubscription(TargetEventStore, [.. definition.EventTypes]));
        history.Commit(definition);
        await history.Store.Save(definition);
    }

    async Task Because() =>
        _error = await Catch.Exception(() =>
            _manager.WaitUntilSubscribed(new EventStoreSubscriptionId(SourceEventStore), TimeSpan.FromSeconds(30)));

    [Fact] void should_not_throw() => _error.ShouldBeNull();
}