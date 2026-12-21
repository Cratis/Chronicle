// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

public class and_the_observer_restores_before_cleanup : a_dormant_event_store_subscription_observer
{
    const string Source = "Source";
    EventStoreSubscriptionsManager _manager;
    ObserverSubscription _restored;

    async Task Establish()
    {
        var observer = Substitute.For<IObserver>();
        observer.GetSubscription().Returns(_ => _observer.GetSubscription());
        observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(call => _observer.UnsubscribeIfInstallation(call.Arg<SubscriptionInstallationId>()));
        (_manager, _) = await given.a_committed_subscription_being_removed.CreateManager(observer, TargetEventStore, new(Source, Source, [event_type]));
        await Wake();
        _restored = await _observer.GetSubscription();
    }

    Task Because() => _manager.Remove(Source);

    [Fact] void should_restore_a_fenceable_subscription() => (_restored.IsSubscribed, _restored.InstallationId == SubscriptionInstallationId.NotSet).ShouldEqual((true, false));
    [Fact] async Task should_unsubscribe_the_restored_observer() => (await _observer.GetSubscription()).IsSubscribed.ShouldBeFalse();
}
