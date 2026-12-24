// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

public class and_the_next_retry_succeeds_after_an_older_one : for_Observer.given.a_partition_replay_of_a_failed_partition
{
    async Task Establish()
    {
        await ReportReplayFailure();
        await _observer.PartitionReplayed(Partition, 2UL, EventSequenceNumber.Unavailable, [], null, _replay);
        await _observer.FailedPartitionRecovered(Partition, 9UL, 9UL, retryStart: _retry.FromSequenceNumber, recoveryToken: _retry.RecoveryToken);
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.ReceiveReminder(Partition, default);
        var next = RetryStarts().Single();
        await _observer.FailedPartitionRecovered(Partition, 9UL, 9UL, retryStart: next.FromSequenceNumber, recoveryToken: next.RecoveryToken);
        await _observer.ReceiveReminder(Partition, default);
    }

    [Fact] void should_clear_the_failure() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    [Fact] void should_start_only_one_retry() => RetryStarts().Count().ShouldEqual(1);

    IEnumerable<RetryFailedPartitionRequest> RetryStarts() => _jobsManager.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == "Start")
        .SelectMany(call => call.GetArguments())
        .OfType<RetryFailedPartitionRequest>();
}
