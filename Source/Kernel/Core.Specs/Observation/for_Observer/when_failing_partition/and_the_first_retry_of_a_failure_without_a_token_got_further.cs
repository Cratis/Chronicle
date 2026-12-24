// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

/// <summary>
/// The failure was stored by an earlier version. Its first retry handled 10 to 49 and then failed at 50.
/// </summary>
public class and_the_first_retry_of_a_failure_without_a_token_got_further : given.an_observer_with_subscription
{
    const string Partition = "partition";
    int _failureWritesBeforeTheJobStarted;
    RetryFailedPartitionRequest _first;
    RetryFailedPartitionRequest _next;

    void Establish()
    {
        _failedPartitionsState.Partitions = [new() { Partition = (Key)Partition, Attempts = [new() { SequenceNumber = 10UL }] }];
        _failedPartitionsStorageStats.ResetCounts();
        _jobsManager
            .When(_ => _.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>()))
            .Do(_ => _failureWritesBeforeTheJobStarted = _failedPartitionsStorageStats.Writes);
    }

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        _first = StartedRetry();
        var writesBeforeTheFirstJob = _failureWritesBeforeTheJobStarted;
        await _observer.PartitionFailed(Partition, 50UL, ["retry"], string.Empty, FailureKind.Handling, null, null, new PartitionFailureContext
        {
            RecoveryToken = _first.RecoveryToken
        });
        _jobsManager.ClearReceivedCalls();
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        _next = StartedRetry();
        _failureWritesBeforeTheJobStarted = writesBeforeTheFirstJob;
    }

    [Fact] void should_start_the_first_retry_from_the_failure() => _first.FromSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_store_the_start_before_the_first_retry() => _failureWritesBeforeTheJobStarted.ShouldEqual(1);
    [Fact] void should_resume_where_the_first_retry_failed() => _next.FromSequenceNumber.ShouldEqual((EventSequenceNumber)50UL);

    RetryFailedPartitionRequest StartedRetry() => _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
}
