// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.given;

public abstract class a_removal_racing_a_reinstallation : an_observer
{
    const string Target = "Target";
    static readonly EventStoreSubscriptionDefinition _original = new("outbox", "Source", [EventType.Unknown]);
    EventStoreSubscriptionsManager _manager;
    CommittedSubscriptionEvents _history;
    protected ObserverSubscription _reinstalled;

    protected virtual EventStoreSubscriptionDefinition Replacement => _original;

    Task Install(EventStoreSubscriptionDefinition definition) =>
        _observer.Subscribe<IEventStoreSubscriptionObserverSubscriber>(ObserverType.External, EventTypeSet.From(definition.EventTypes), SiloAddress.Zero, Target);

    async Task Establish()
    {
        await Install(_original);
        var observer = Substitute.For<IObserver>();
        observer.GetSubscription().Returns(_ => _observer.GetSubscription());
        observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(async call =>
        {
            // Let the new registration install between the manager's read and the cleanup turn.
            _history.Commit(Replacement);
            await Install(Replacement);
            _reinstalled = await _observer.GetSubscription();
            return await _observer.UnsubscribeIfInstallation(call.Arg<SubscriptionInstallationId>());
        });
        observer.Unsubscribe().Returns(_ => _observer.Unsubscribe());
        (_manager, _history) = await a_committed_subscription_being_removed.CreateManager(observer, Target, _original);
    }

    protected Task Remove() => _manager.Remove(_original.Identifier);
}
