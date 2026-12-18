// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

/// <summary>
/// A removal whose observer cannot be stopped must still fail closed: a rolled-back reservation has no removal event
/// that would retry it, so leaving the definition behind would keep the subscription forwarding.
/// </summary>
public class a_subscription_whose_observer_cannot_be_stopped : Specification
{
    const string TargetEventStore = "Core";
    const string SourceEventStore = "Lobby";

    TestKitSilo _silo;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    Exception _error;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        _silo.AddEventStoreStorage();
        _silo.AddService(Substitute.For<ILocalSiloDetails>());

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([Concepts.EventStoreNamespaceName.Default]);
        _silo.AddProbe(_ => namespaces);

        _observer = Substitute.For<IObserver>();
        _observer.IsSubscribed().Returns(true);
        _silo.AddProbe(_ => _observer);

        _manager = await _silo.UsingObserverDefinitions().CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        await _manager.Add(
            new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new Concepts.EventStoreName(SourceEventStore),
                [new Concepts.Events.EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", Concepts.Events.EventTypeGeneration.First)]));

        _observer.Unsubscribe().Returns(Task.FromException(new InvalidOperationException("observer unavailable")));
    }

    async Task Because() => _error = await Catch.Exception(() => _manager.Remove(new EventStoreSubscriptionId(SourceEventStore)));

    [Fact] void should_surface_the_failure() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_still_remove_the_definition() =>
        _silo.StorageManager.GetStorage<EventStoreSubscriptionsState>(typeof(EventStoreSubscriptionsManager).FullName!).State.Subscriptions.ShouldBeEmpty();
}
