// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_clearing_a_webhook_retirement_fails_after_commit : given.a_webhook_reactivation_whose_retirement_clearing_fails
{
    bool _retiredAfterReload;
    bool _establishedBeforeSubscriptionTick;

    async Task Because()
    {
        await FailClearingAndTickTheSealedActivation(afterCommit: true);
        await ActivateFromStorage();
        _retiredAfterReload = _stateStorage.State.WebhookRetirement is not null;
        await TickReactivation(TimeSpan.FromMinutes(2));
        _establishedBeforeSubscriptionTick = await _observer.IsSubscriptionEstablished();
        await TickSubscription();
        await DeliverParkedEvents();
    }

    [Fact] void should_reach_the_failing_write() => _snapshottingStateStorage.ClearingFailureReached.ShouldBeTrue();
    [Fact] void should_keep_the_reminder_on_the_sealed_activation() => _reminderAfterSealedTick.ShouldNotBeNull();
    [Fact] void should_not_send_a_request_from_the_sealed_activation() => _requestsAfterSealedTick.ShouldEqual(1);
    [Fact] void should_no_longer_be_retired_after_the_reload() => _retiredAfterReload.ShouldBeFalse();
    [Fact] void should_remove_the_reminder_on_the_next_tick() => ShouldRemoveReactivationReminder();
    [Fact] void should_not_send_another_request() => _retries.Count.ShouldEqual(1);
    [Fact] void should_not_be_subscribed_by_the_reload_alone() => _establishedBeforeSubscriptionTick.ShouldBeFalse();
    [Fact] async Task should_subscribe_on_the_subscription_reminder() => (await _observer.IsSubscriptionEstablished()).ShouldBeTrue();
    [Fact] void should_resume_delivery_at_the_unacknowledged_event() => _delivered.ShouldEqual([(EventSequenceNumber)42UL, (EventSequenceNumber)60UL]);
    [Fact] async Task should_end_the_subscription_reminder() => (await GetSubscriptionReminder()).ShouldBeNull();
}
