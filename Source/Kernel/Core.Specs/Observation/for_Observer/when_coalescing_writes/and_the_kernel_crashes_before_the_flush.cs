// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_coalescing_writes;

public class and_the_kernel_crashes_before_the_flush : given.an_observer_with_subscription
{
    bool _wakeupArmedBeforeSaving;
    FailedPartitionId _failureId;
    IGrainReminder _wakeup;

    protected override Configuration.Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 600 };

    async Task Establish()
    {
        _eventStoreNamespaceStorage.FailedPartitions.When(storage => storage.Save(_observerId, Arg.Any<FailedPartitions>())).Do(_ =>
            _wakeupArmedBeforeSaving = _silo.ReminderRegistry.Mock.Invocations.Any(call => call.Method.Name == "RegisterOrUpdateReminder" && Equals(call.Arguments[1], Observer.FailedPartitionWakeupReminderName)));
        await _observer.PartitionFailed("partition", 42UL, ["Failed"], "stack");
        _failureId = _failedPartitionsState.Partitions.Single().Id;
    }

    async Task Because()
    {
        await Crash();
        _wakeup = await _observer.RegisterOrUpdateReminder(Observer.FailedPartitionWakeupReminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        await _observer.ReceiveReminder(Observer.FailedPartitionWakeupReminderName, default);
    }

    [Fact] void should_arm_the_wakeup_before_saving_the_failure() => _wakeupArmedBeforeSaving.ShouldBeTrue();
    [Fact] void should_restore_the_retry_reminder_of_the_saved_failure() => _silo.ReminderRegistry.Mock.Verify(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.PartitionReminderName(_failureId), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Once);
    [Fact] void should_release_the_wakeup() => _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), _wakeup), Times.Once);
}
