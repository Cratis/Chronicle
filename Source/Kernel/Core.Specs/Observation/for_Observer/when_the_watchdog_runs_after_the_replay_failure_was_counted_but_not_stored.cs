// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_the_watchdog_runs_after_the_replay_failure_was_counted_but_not_stored : given.an_observer_with_an_ownerless_partition_replay
{
    bool _remindersAreAvailable;
    bool _heldWithoutReminder;
    string _reminderName;

    void Establish() => _silo.ReminderRegistry.Mock
        .Setup(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
        .Returns((GrainId _, string name, TimeSpan _, TimeSpan _) =>
        {
            // The failure is stored when either its own reminder or the shared wakeup is registered, so both have to fail.
            var isOwnReminder = Failed.Any(_ => Observer.PartitionReminderName(_.Id) == name);
            if (!isOwnReminder && name != Observer.FailedPartitionWakeupReminderName) return Task.FromResult(new Mock<IGrainReminder>().Object);
            if (!_remindersAreAvailable) return Task.FromException<IGrainReminder>(new InvalidOperationException("reminders unavailable"));
            if (isOwnReminder) _reminderName = name;
            return Task.FromResult(new Mock<IGrainReminder>().Object);
        });

    async Task Because()
    {
        await RouteAndRepair();
        await _observer.RunWatchdogAsync();
        _heldWithoutReminder = _stateStorage.State.ReplayingPartitions.Contains(_partition);

        _remindersAreAvailable = true;
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_keep_the_hold_while_the_failure_is_not_stored() => _heldWithoutReminder.ShouldBeTrue();
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_count_the_failure_once() => Failed.Single().Attempts.Count().ShouldEqual(1);
    [Fact] void should_register_the_retry() => _reminderName.ShouldNotBeNull();
}
