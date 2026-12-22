// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_reactivating_a_gone_webhook_while_its_target_is_temporarily_unresolvable : given.a_gone_retired_webhook_with_a_manager
{
    WebhookRetirement? _retirementAfterRegistration;
    EventSequenceNumber _cursorAfterRegistration;

    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        _retirementAfterRegistration = _stateStorage.State.WebhookRetirement;
        _cursorAfterRegistration = _failedPartitionsState.Partitions.Single().EffectiveRecoveryCursor.Position;
        await TickReactivation(TimeSpan.FromMinutes(1));

        _validationUnavailable = false;
        await TickReactivation(TimeSpan.FromMinutes(2));
        await DeliverParkedEvents();
    }

    [Fact] void should_keep_the_retirement_when_the_target_is_unresolvable() => _retirementAfterRegistration.ShouldNotBeNull();
    [Fact] void should_keep_the_first_unacknowledged_event_when_the_target_is_unresolvable() => _cursorAfterRegistration.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_schedule_reactivation_after_one_minute() => ShouldSchedule(TimeSpan.FromMinutes(1));
    [Fact] void should_back_off_when_validation_is_still_unavailable() => ShouldSchedule(TimeSpan.FromMinutes(2));
    [Fact] void should_clear_retirement_after_validation_succeeds() => _stateStorage.State.WebhookRetirement.ShouldBeNull();
    [Fact] void should_deliver_from_the_parked_cursor_to_the_replay_boundary() => _delivered.ShouldEqual([(EventSequenceNumber)42UL, (EventSequenceNumber)60UL]);
    [Fact] void should_remove_the_reactivation_reminder_after_validation_succeeds() => ShouldRemoveReactivationReminder();
    [Fact] void should_not_keep_the_retry_in_the_manager() =>
        _managerSilo.ReminderRegistry.Mock.Verify(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Never);

    void ShouldSchedule(TimeSpan delay) =>
        _silo.ReminderRegistry.Mock.Verify(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), _reminderName, delay, delay), Times.Once);
}
