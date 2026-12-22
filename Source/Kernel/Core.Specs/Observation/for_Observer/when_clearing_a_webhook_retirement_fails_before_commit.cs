// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_clearing_a_webhook_retirement_fails_before_commit : given.a_webhook_reactivation_whose_retirement_clearing_fails
{
    bool _retiredAfterReload;
    IGrainReminder? _reminderAfterReload;

    async Task Because()
    {
        await FailClearingAndTickTheSealedActivation(afterCommit: false);
        await ActivateFromStorage();
        _retiredAfterReload = _stateStorage.State.WebhookRetirement is not null;
        _reminderAfterReload = await _silo.ReminderRegistry.GetReminder(default, _reminderName);
        await TickReactivation(TimeSpan.FromMinutes(2));
    }

    [Fact] void should_reach_the_failing_write() => _snapshottingStateStorage.ClearingFailureReached.ShouldBeTrue();
    [Fact] void should_keep_the_reminder_on_the_sealed_activation() => _reminderAfterSealedTick.ShouldNotBeNull();
    [Fact] void should_not_send_a_request_from_the_sealed_activation() => _requestsAfterSealedTick.ShouldEqual(1);
    [Fact] void should_still_be_retired_after_the_reload() => _retiredAfterReload.ShouldBeTrue();
    [Fact] void should_still_have_the_reminder_after_the_reload() => _reminderAfterReload.ShouldNotBeNull();
    [Fact] void should_send_one_request_on_the_next_tick() => _retries.Count.ShouldEqual(2);
}
