// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

/// <summary>
/// The observer forwards a batch only when it can read the committed definition; without one it moves past the events.
/// The definition must therefore still be committed until the observer has stopped, or events delivered during removal
/// are skipped and a later subscription resumes after them.
/// </summary>
public class a_subscription_whose_observer_is_still_delivering : Specification
{
    const string TargetEventStore = "Core";
    const string SourceEventStore = "Lobby";

    TestKitSilo _silo;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    bool _definitionCommittedWhenObserverStopped;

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
        _observer.Unsubscribe().Returns(_ =>
        {
            var state = _silo.StorageManager.GetStorage<EventStoreSubscriptionsState>(typeof(EventStoreSubscriptionsManager).FullName!).State;
            _definitionCommittedWhenObserverStopped = state.Subscriptions.Any(s => s.Identifier == new EventStoreSubscriptionId(SourceEventStore));
            return Task.CompletedTask;
        });
        _silo.AddProbe(_ => _observer);

        _manager = await _silo.UsingObserverDefinitions().CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        await _manager.Add(
            new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new Concepts.EventStoreName(SourceEventStore),
                [new Concepts.Events.EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", Concepts.Events.EventTypeGeneration.First)]));
    }

    async Task Because() => await _manager.Remove(new EventStoreSubscriptionId(SourceEventStore));

    [Fact] void should_keep_the_definition_committed_until_the_observer_has_stopped() => _definitionCommittedWhenObserverStopped.ShouldBeTrue();
    [Fact] void should_remove_the_definition_once_the_observer_has_stopped() =>
        _silo.StorageManager.GetStorage<EventStoreSubscriptionsState>(typeof(EventStoreSubscriptionsManager).FullName!).State.Subscriptions.ShouldBeEmpty();
}
