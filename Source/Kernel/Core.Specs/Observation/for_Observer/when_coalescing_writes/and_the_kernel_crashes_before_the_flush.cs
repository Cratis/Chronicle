// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_coalescing_writes;

public class and_the_kernel_crashes_before_the_flush : given.an_observer_with_subscription
{
    bool _wakeupArmedBeforeSaving;
    FailedPartitionId _failureId;
    IGrainReminder _wakeup;
    bool _wakeupSurvivedUnrelatedFlush;

    protected override Configuration.Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 600 };

    async Task Establish()
    {
        var armedBeforeSaving = false;
        _eventStoreNamespaceStorage.FailedPartitions.When(storage => storage.Save(_observerId, Arg.Any<FailedPartitions>())).Do(_ =>
            armedBeforeSaving = _silo.ReminderRegistry.Mock.Invocations.Any(call => call.Method.Name == "RegisterOrUpdateReminder" && Equals(call.Arguments[1], Observer.FailedPartitionWakeupReminderName)));
        await _observer.PartitionFailed("partition", 42UL, ["Failed"], "stack");

        // Read before the crash: the other failure is saved later and would overwrite the answer.
        _wakeupArmedBeforeSaving = armedBeforeSaving;
        _failureId = _failedPartitionsState.Partitions.Single().Id;
    }

    async Task Because()
    {
        await Crash(keepReminders: true);
        _wakeup = await _observer.GetReminder(Observer.FailedPartitionWakeupReminderName) ?? throw new InvalidOperationException("The shared wakeup was not scheduled.");
        await _observer.PartitionFailed("another partition", 43UL, ["Failed"], "stack");
        await _observer.RunWatchdogAsync();
        var remainingWakeup = await _observer.GetReminder(Observer.FailedPartitionWakeupReminderName);
        _wakeupSurvivedUnrelatedFlush = ReferenceEquals(remainingWakeup, _wakeup);
        if (remainingWakeup is not null)
        {
            await _observer.ReceiveReminder(remainingWakeup.ReminderName, default);
        }
    }

    [Fact] void should_arm_the_wakeup_before_saving_the_failure() => _wakeupArmedBeforeSaving.ShouldBeTrue();
    [Fact] void should_keep_the_wakeup_when_flushing_only_the_other_failure() => _wakeupSurvivedUnrelatedFlush.ShouldBeTrue();
    [Fact] async Task should_restore_the_retry_reminder_of_the_saved_failure() => (await _observer.GetReminder(Observer.PartitionReminderName(_failureId))).ShouldNotBeNull();
    [Fact] async Task should_release_the_wakeup() => (await _observer.GetReminder(Observer.FailedPartitionWakeupReminderName)).ShouldBeNull();
}
