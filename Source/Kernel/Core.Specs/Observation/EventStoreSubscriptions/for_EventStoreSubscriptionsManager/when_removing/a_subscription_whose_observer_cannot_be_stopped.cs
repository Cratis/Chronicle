// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

/// <summary>
/// A committed removal whose observer cannot be stopped must still fail closed.
/// Leaving the definition behind would keep the subscription forwarding until cleanup succeeds.
/// </summary>
public class a_subscription_whose_observer_cannot_be_stopped : Specification
{
    const string TargetEventStore = "Core";
    const string SourceEventStore = "Lobby";

    TestKitSilo _silo;
    CommittedSubscriptionEvents _history;
    EventStoreSubscriptionsManager _manager;
    IObserver _observer;
    Exception _error;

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
        _silo.AddProbe(_ => _observer);

        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        var definition = new EventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(SourceEventStore),
                new Concepts.EventStoreName(SourceEventStore),
                [new Concepts.Events.EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", Concepts.Events.EventTypeGeneration.First)]);
        _history.Commit(definition);
        await _history.Store.Save(definition);
        _history.Commit(definition.Identifier, new EventStoreSubscriptionRemoved());

        _observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(Task.FromException<bool>(new InvalidOperationException("observer unavailable")));
    }

    async Task Because() => _error = await Catch.Exception(() => _manager.Remove(new EventStoreSubscriptionId(SourceEventStore)));

    [Fact] void should_not_fail_the_trigger_after_the_removal_commits() => _error.ShouldBeNull();
    [Fact] async Task should_still_remove_the_definition() =>
        (await _history.Store.Get(SourceEventStore)).ShouldBeNull();
}
