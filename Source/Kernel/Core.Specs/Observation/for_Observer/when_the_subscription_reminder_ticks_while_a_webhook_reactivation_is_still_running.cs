// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_the_subscription_reminder_ticks_while_a_webhook_reactivation_is_still_running : given.a_webhook_reactivation_whose_retirement_clearing_fails
{
    bool _retiredDuringTick;
    bool _retiredAfterReload;
    bool _establishedAfterReload;
    IGrainReminder? _reminderAfterTick;

    async Task Because()
    {
        _snapshottingStateStorage.LoseWritesAfterClearingOfWebhookRetirement();
        HoldNextSubscribe();
        await DeliverRetries();
        _retiredDuringTick = (await _observer.GetInformation()).State.WebhookRetirement is not null;
        await Catch.Exception(TickSubscription);
        _reminderAfterTick = await GetSubscriptionReminder();

        await ReleaseHeldSubscribe();
        _snapshottingStateStorage.AcceptWrites();
        await ActivateFromStorage();
        _retiredAfterReload = _stateStorage.State.WebhookRetirement is not null;
        _establishedAfterReload = await _observer.IsSubscriptionEstablished();
        await TickReactivation(TimeSpan.FromMinutes(2));
        await TickSubscription();
        await DeliverParkedEvents();
    }

    [Fact] void should_still_be_retired_when_the_reminder_ticks() => _retiredDuringTick.ShouldBeTrue();
    [Fact] void should_keep_the_subscription_reminder() => _reminderAfterTick.ShouldNotBeNull();
    [Fact] void should_no_longer_be_retired_after_the_reload() => _retiredAfterReload.ShouldBeFalse();
    [Fact] void should_not_be_subscribed_by_the_reload_alone() => _establishedAfterReload.ShouldBeFalse();
    [Fact] async Task should_subscribe_on_the_subscription_reminder() => (await _observer.IsSubscriptionEstablished()).ShouldBeTrue();
    [Fact] void should_resume_delivery_at_the_unacknowledged_event() => _delivered.ShouldEqual([(EventSequenceNumber)42UL, (EventSequenceNumber)60UL]);
    [Fact] async Task should_end_the_subscription_reminder() => (await GetSubscriptionReminder()).ShouldBeNull();
}
