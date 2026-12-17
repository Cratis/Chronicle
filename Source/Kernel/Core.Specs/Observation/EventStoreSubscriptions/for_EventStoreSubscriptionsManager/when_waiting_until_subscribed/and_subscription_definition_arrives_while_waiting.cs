// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_waiting_until_subscribed;

/// <summary>
/// A legacy caller can reach its wait before the committed registration is published, even though the reactor cannot run during the wait.
/// </summary>
public class and_subscription_definition_arrives_while_waiting : Specification
{
    const string TargetEventStore = "Lobby";
    const string SourceEventStore = "StudioAdmin";

    TestKitSilo _silo;
    EventStoreSubscriptionsManager _manager;
    EventStoreSubscriptionDefinition _definition;
    Exception _error;
    CommittedSubscriptionEvents _history;

    async Task Establish()
    {
        _silo = new TestKitSilo();
        var storage = _silo.AddEventStoreStorage();
        _silo.AddObserverDefinitions(storage);
        _history = _silo.AddCommittedSubscriptions(storage, TargetEventStore);

        var localSiloDetails = Substitute.For<ILocalSiloDetails>();
        _silo.AddService(localSiloDetails);

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([EventStoreNamespaceName.Default]);
        _silo.AddProbe(_ => namespaces);

        var observer = Substitute.For<IObserver>();
        observer.IsSubscribed().Returns(true);
        observer.IsSubscriptionEstablished().Returns(true);
        _silo.AddProbe(_ => observer);

        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);

        _definition = new EventStoreSubscriptionDefinition(
            new EventStoreSubscriptionId(SourceEventStore),
            new EventStoreName(SourceEventStore),
            [new EventType("5db7cfa2-0fcb-4791-b174-83ff2806d654", EventTypeGeneration.First)]);
        observer.GetSubscription().Returns(SubscriptionsManagerContext.LiveSubscription(TargetEventStore, [.. _definition.EventTypes]));

        // The legacy caller triggers Add before appending.
        await _manager.Add(_definition);
    }

    async Task Because()
    {
        // The in-memory probes let the first poll finish before this call yields to the spec.
        var waitTask = _manager.WaitUntilSubscribed(_definition.Identifier, TimeSpan.FromSeconds(2));
        _history.Commit(_definition);

        // No reactor Add: its turn would be queued behind this wait on a real silo.
        _error = await Catch.Exception(() => waitTask);
    }

    [Fact] void should_complete_without_a_reactor_turn() => _error.ShouldBeNull();

    [Fact] async Task should_publish_the_committed_definition() =>
        EventStoreSubscriptionCoverage.Matches(await _history.Store.Get(_definition.Identifier), _definition).ShouldBeTrue();
}
