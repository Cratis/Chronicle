// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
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
        var subscription = SubscriptionsManagerContext.LiveSubscription(Target, [EventType.Unknown]) with { InstallationId = SubscriptionInstallationId.New() };
        _observer = Substitute.For<IObserver>();
        _observer.GetSubscription().Returns(_ => subscription);
        _observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(call =>
        {
            if (!subscription.IsSubscribed || subscription.InstallationId != call.Arg<SubscriptionInstallationId>()) return false;
            subscription = ObserverSubscription.Unsubscribed;
            return true;
        });

        (_manager, _history) = await CreateManager(_observer, Target, new(_id, Source, [EventType.Unknown]));
    }

    internal static async Task<(EventStoreSubscriptionsManager Manager, CommittedSubscriptionEvents History)> CreateManager(
        IObserver observer,
        EventStoreName target,
        EventStoreSubscriptionDefinition definition)
    {
        var silo = new TestKitSilo();
        var storage = silo.AddEventStoreStorage();
        silo.AddObserverDefinitions(storage);
        var history = silo.AddCommittedSubscriptions(storage, target);
        silo.AddService(Substitute.For<ILocalSiloDetails>());

        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([EventStoreNamespaceName.Default]);
        silo.AddProbe(_ => namespaces);
        silo.AddProbe(_ => observer);

        var manager = await silo.CreateGrainAsync<EventStoreSubscriptionsManager>(target.Value);
        history.Commit(definition);
        await history.Store.Save(definition);
        history.Commit(definition.Identifier, new EventStoreSubscriptionRemoved());
        return (manager, history);
    }
}
