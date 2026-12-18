// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.given;

public class a_committed_subscription_being_removed : Specification
{
    const string Target = "Core";
    const string Source = "Lobby";
    protected static readonly EventStoreSubscriptionId _id = new(Source);

    protected EventStoreSubscriptionsManager _manager;
    protected IObserver _observer;
    internal CommittedSubscriptionEvents _history;

    async Task Establish()
    {
        var silo = new TestKitSilo();
        var storage = silo.AddEventStoreStorage();
        _history = silo.AddCommittedSubscriptions(storage, Target);
        silo.AddService(Substitute.For<ILocalSiloDetails>());
        silo.AddObserverDefinitions(storage);

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([EventStoreNamespaceName.Default]);
        silo.AddProbe(_ => namespaces);

        EventTypeSet types = [EventType.Unknown];
        _observer = Substitute.For<IObserver>();
        _observer.IsSubscribed().Returns(true);
        _observer.IsSubscriptionEstablished().Returns(true);
        _observer.GetSubscription().Returns(SubscriptionsManagerContext.LiveSubscription(Target, types));
        silo.AddProbe(_ => _observer);

        _history.Commit(new EventStoreSubscriptionDefinition(_id, Source, [.. types]));
        _manager = await silo.CreateGrainAsync<EventStoreSubscriptionsManager>(Target);
        _history.Commit(_id, new EventStoreSubscriptionRemoved());
    }
}
