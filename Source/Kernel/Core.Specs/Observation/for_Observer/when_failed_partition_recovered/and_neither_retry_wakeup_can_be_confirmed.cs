// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Moq;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

public class and_neither_retry_wakeup_can_be_confirmed : for_Observer.given.a_partition_replay_of_a_failed_partition
{
    readonly InvalidOperationException _canonicalWriteError = new("Canonical reminder write failed");
    readonly InvalidOperationException _sharedWriteError = new("Shared reminder write failed");
    FailedPartitionId _episode;
    Exception? _completionError;

    async Task Establish()
    {
        await ReportReplayFailure();
        await _observer.PartitionReplayed(Partition, 2UL, EventSequenceNumber.Unavailable, [], null, _replay);
        _episode = _failedPartitionsStorage.State.Partitions.Single().Id;
        var canonical = Observer.PartitionReminderName(_episode);
        await _observer.UnregisterReminder((await _observer.GetReminder(canonical))!);
        _silo.ReminderRegistry.Mock.Setup(registry => registry.RegisterOrUpdateReminder(
            It.IsAny<GrainId>(), canonical, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).ThrowsAsync(_canonicalWriteError);
        _silo.ReminderRegistry.Mock.Setup(registry => registry.RegisterOrUpdateReminder(
            It.IsAny<GrainId>(), Observer.FailedPartitionWakeupReminderName, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).ThrowsAsync(_sharedWriteError);
    }

    async Task Because() => _completionError = await Catch.Exception(() => _observer.FailedPartitionRecovered(
        Partition, 9UL, 9UL, retryStart: _retry.FromSequenceNumber, recoveryToken: _retry.RecoveryToken));

    [Fact] void should_surface_the_failure_to_write_both_wakeups() => ((AggregateException)_completionError!).InnerExceptions
        .SequenceEqual([_sharedWriteError, _canonicalWriteError]).ShouldBeTrue();
    [Fact] void should_not_settle_the_current_failure() => _failedPartitionsStorage.State.Partitions.Single().Id.ShouldEqual(_episode);
}
