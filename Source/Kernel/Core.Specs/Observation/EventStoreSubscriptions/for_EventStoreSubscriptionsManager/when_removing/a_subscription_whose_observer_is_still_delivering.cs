// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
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
    CommittedSubscriptionEvents _history;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    bool _definitionCommittedWhenObserverStopped;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        var storage = _silo.AddEventStoreStorage();
        _silo.AddObserverDefinitions(storage);
        _history = _silo.AddCommittedSubscriptions(storage, TargetEventStore);
        _silo.AddService(Substitute.For<ILocalSiloDetails>());

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([Concepts.EventStoreNamespaceName.Default]);
        _silo.AddProbe(_ => namespaces);

        _observer = Substitute.For<IObserver>();
        _observer.GetSubscription().Returns(SubscriptionsManagerContext.LiveSubscription(TargetEventStore, []));
        _observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(async _ =>
        {
            _definitionCommittedWhenObserverStopped = await _history.Store.Get(SourceEventStore) is not null;
            return true;
        });
        _silo.AddProbe(_ => _observer);

        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        var definition = new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new Concepts.EventStoreName(SourceEventStore),
                [new Concepts.Events.EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", Concepts.Events.EventTypeGeneration.First)]);
        _history.Commit(definition);
        await _history.Store.Save(definition);
        _history.Commit(definition.Identifier, new EventStoreSubscriptionRemoved());
    }

    async Task Because() => await _manager.Remove(new EventStoreSubscriptionId(SourceEventStore));

    [Fact] void should_remove_the_definition_before_stopping_the_observer() => _definitionCommittedWhenObserverStopped.ShouldBeFalse();
    [Fact] void should_stop_the_observer() => _observer.Received(1).UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>());
    [Fact] async Task should_keep_the_definition_removed_after_the_observer_has_stopped() =>
        (await _history.Store.Get(SourceEventStore)).ShouldBeNull();
}
