// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_retry_reminder_overlaps_a_new_deferral : given.an_observer_with_subscription
{
    const string Partition = "partition";
    readonly TaskCompletionSource _unregistering = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _allowDeletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    string _reminderName;
    bool _deletedAfterStart;
    bool _deferralWasRegisteredBeforeDeletion;
    PartitionDeferral _deferral;

    async Task Establish()
    {
        await _observer.PartitionFailed(Partition, 42UL, ["failure"], string.Empty);
        _reminderName = Observer.PartitionReminderName(_failedPartitionsState.Partitions.Single().Id);
        _silo.ReminderRegistry.Mock.Setup(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), It.Is<IGrainReminder>(row => row.ReminderName == _reminderName)))
            .Returns(async () =>
            {
                _deletedAfterStart = _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Any();
                _unregistering.SetResult();
                await _allowDeletion.Task;
                _deferralWasRegisteredBeforeDeletion = _silo.ReminderRegistry.Mock.Invocations.Count(call =>
                    call.Method.Name == nameof(Orleans.Timers.IReminderRegistry.RegisterOrUpdateReminder) && Equals(call.Arguments[1], _reminderName)) > 1;
            });
    }

    async Task Because()
    {
        var tick = _observer.ReceiveReminder(_reminderName, default);
        await _unregistering.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), new(42));
        var defer = _observer.PartitionDeferred(Partition, _deferral);
        _allowDeletion.SetResult();
        await Task.WhenAll(tick, defer).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_not_consume_a_row_before_a_job_has_taken_over() => _deletedAfterStart.ShouldBeTrue();
    [Fact] void should_serialize_deletion_before_registering_the_new_wakeup() => _deferralWasRegisteredBeforeDeletion.ShouldBeFalse();
    [Fact] void should_keep_the_new_deferral() => _failedPartitionsState.Partitions.Single().Deferral!.Id.ShouldEqual(_deferral.Id);
    [Fact] async Task should_keep_the_new_deferral_wakeup() => (await _observer.GetReminder(_reminderName)).ShouldNotBeNull();
}
