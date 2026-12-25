// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

/// <summary>
/// A failure and a retry stored by an earlier version have no token. The retry skipped the first failed event, then failed.
/// </summary>
public class and_a_retry_without_a_token_started_after_the_first_failure : given.an_observer_with_subscription
{
    const string Partition = "SomePartition";
    FailedPartition _failure;

    void Establish()
    {
        _failure = new() { Partition = (Key)Partition, Attempts = [new() { SequenceNumber = 42UL }, new() { SequenceNumber = 44UL }] };
        _failedPartitionsState.Partitions = [_failure];
    }

    async Task Because()
    {
        await _observer.PartitionFailed(Partition, 45UL, ["retry"], string.Empty);
        await _observer.ReceiveReminder(Partition, default);
    }

    [Fact] void should_keep_the_first_failure_as_the_start() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(42));
    [Fact] void should_schedule_the_next_retry() => _silo.ReminderRegistry.Mock.Verify(_ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.PartitionReminderName(_failure.Id), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Once);
    [Fact] void should_start_the_next_retry_from_the_first_failure() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
        Arg.Is<RetryFailedPartitionRequest>(request => request.FromSequenceNumber == (EventSequenceNumber)42UL));
}
