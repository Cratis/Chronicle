// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_legacy_history_may_be_incomplete : given.an_observer_with_a_failed_partition
{
    readonly for_Observer.given.RecordingObserverLogger _logs = new();

    protected override ILogger<Observer> CreateLogger() => _logs;

    void Establish() => _failure.Attempts =
        [new() { SequenceNumber = EventSequenceNumber.Unavailable }, .. Enumerable.Range(8, 49).Select(position => new FailedPartitionAttempt { SequenceNumber = (ulong)position })];

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_use_the_earliest_retained_position_both_times() => _jobsManager.Received(2).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
        Arg.Is<RetryFailedPartitionRequest>(request => request.FromSequenceNumber == (EventSequenceNumber)8UL));

    [Fact] void should_warn_once_for_the_partition() => _logs.Warnings.Count(message => message.Contains(Partition, StringComparison.Ordinal)).ShouldEqual(1);
}
