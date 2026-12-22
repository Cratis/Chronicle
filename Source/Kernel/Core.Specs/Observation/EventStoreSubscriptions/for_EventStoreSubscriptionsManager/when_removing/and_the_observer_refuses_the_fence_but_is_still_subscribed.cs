// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_removing;

public class and_the_observer_refuses_the_fence_but_is_still_subscribed : given.a_committed_subscription_being_removed
{
    SubscriptionInstallationId _replacement;

    async Task Establish()
    {
        var current = await _observer.GetSubscription();
        _replacement = SubscriptionInstallationId.New();
        _observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(call =>
        {
            // A restore can replace an installation without a new registration in the log.
            current = current.IsSubscribed && call.Arg<SubscriptionInstallationId>() != _replacement
                ? current with { InstallationId = _replacement }
                : ObserverSubscription.Unsubscribed;
            return !current.IsSubscribed;
        });
        _observer.GetSubscription().Returns(_ => current);
    }

    Task Because() => _manager.Remove(_id);

    [Fact] async Task should_keep_the_subscription_reminder() =>
        (await _manager.GetReminder($"event-store-subscription-subscribe:{_id.Value}")).ShouldNotBeNull();

    [Fact] async Task should_leave_the_newer_installation_in_place_until_the_next_fold() =>
        (await _observer.GetSubscription()).InstallationId.ShouldEqual(_replacement);
}
