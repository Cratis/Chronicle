// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;
using Moq;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_waking;

public class and_delivery_storage_fails : given.a_scheduled_appends_grain
{
    readonly InvalidOperationException _deliveryFailure = new();
    Exception? _failure;
    bool _storageUnavailable;

    /// <inheritdoc/>
    protected override IScheduledAppendsStorage SchedulesStorage { get; } = Substitute.For<IScheduledAppendsStorage>();

    async Task Establish()
    {
        // This first schedule is written directly, as it would be when committed with an append.
        await _schedules.Schedule(new(EventSequenceId, Key, 1, "vessel-1", _eventType.Id, _now, "{}", "fingerprint", ScheduledAppendState.Pending, _now));
        SchedulesStorage.GetDue(Arg.Any<DateTimeOffset>(), Arg.Any<int>()).Returns(_ =>
        {
            _storageUnavailable = true;
            return Task.FromException<IEnumerable<ScheduledAppend>>(_deliveryFailure);
        });
        SchedulesStorage.GetNextDue().Returns(_ => _storageUnavailable
            ? Task.FromException<DateTimeOffset?>(new InvalidOperationException())
            : _schedules.GetNextDue());
    }

    async Task Because() => _failure = await Catch.Exception(_grain.Wake);

    [Fact] void should_install_the_durable_wake_reminder() => _silo.ReminderRegistry.Mock.Verify(
        registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()),
        Times.Once);

    [Fact] void should_propagate_the_delivery_failure() => ReferenceEquals(_failure, _deliveryFailure).ShouldBeTrue();
}
