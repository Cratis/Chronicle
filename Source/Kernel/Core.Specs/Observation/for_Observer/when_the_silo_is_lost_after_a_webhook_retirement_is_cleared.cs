// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_the_silo_is_lost_after_a_webhook_retirement_is_cleared : given.a_webhook_reactivation_whose_retirement_clearing_fails
{
    bool _retiredAfterReload;
    bool _establishedBeforeSubscriptionTick;

    async Task Because()
    {
        _snapshottingStateStorage.LoseWritesAfterClearingOfWebhookRetirement();
        await DeliverRetries();
        _snapshottingStateStorage.AcceptWrites();
        await ActivateFromStorage();
        _retiredAfterReload = _stateStorage.State.WebhookRetirement is not null;
        _establishedBeforeSubscriptionTick = await _observer.IsSubscriptionEstablished();
        await TickReactivation(TimeSpan.FromMinutes(2));
        await TickSubscription();
        await DeliverParkedEvents();
    }

    [Fact] void should_no_longer_be_retired_after_the_reload() => _retiredAfterReload.ShouldBeFalse();
    [Fact] void should_not_be_subscribed_by_the_reload_alone() => _establishedBeforeSubscriptionTick.ShouldBeFalse();
    [Fact] void should_remove_the_reactivation_reminder() => ShouldRemoveReactivationReminder();
    [Fact] async Task should_subscribe_on_the_subscription_reminder() => (await _observer.IsSubscriptionEstablished()).ShouldBeTrue();
    [Fact] void should_resume_delivery_at_the_unacknowledged_event() => _delivered.ShouldEqual([(EventSequenceNumber)42UL, (EventSequenceNumber)60UL]);
    [Fact] async Task should_end_the_subscription_reminder() => (await GetSubscriptionReminder()).ShouldBeNull();
}
