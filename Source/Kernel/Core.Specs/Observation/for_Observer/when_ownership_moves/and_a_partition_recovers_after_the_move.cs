// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_a_partition_recovers_after_the_move : given.a_live_observer_with_guarded_state
{
    IGrainReminder _alertReminder;
    ObserverState _before;
    Exception? _callFailure;
    Exception? _turnFailure;

    async Task Establish()
    {
        await _observer.RegisterOrUpdateReminder(Observer.AlertReminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        _alertReminder = await _observer.GetReminder(Observer.AlertReminderName);
    }

    async Task Because()
    {
        await MoveDefinition();
        _before = await _guarded.Get(_observerId);
        _callFailure = await Catch.Exception(() =>
            _observer.FailedPartitionPartiallyRecovered("partition", 43UL).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
        _turnFailure = await Catch.Exception(() => _silo.TimerRegistry.FireAllAsync().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System));
    }

    [Fact] void should_finish() => _callFailure.ShouldBeNull();
    [Fact] void should_leave_in_the_following_turn() => _turnFailure.ShouldBeNull();
    [Fact] async Task should_keep_the_new_owners_state_unchanged() => AssertUnchangedSnapshot(_before, await _guarded.Get(_observerId));
    [Fact] async Task should_be_disconnected() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Disconnected>();
    [Fact] void should_unregister_the_alert_reminder_once() => _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), _alertReminder), Times.Once);
}
