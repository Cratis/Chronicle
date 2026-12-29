// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

/// <summary>
/// A failure and a stopped job stored by an earlier version have no token. The job would skip the first failed event.
/// </summary>
public class and_a_stored_job_without_a_token_starts_after_the_first_failure : given.an_observer_with_a_failed_partition
{
    JobState _storedJob;

    void Establish()
    {
        _failure.Attempts = [new() { SequenceNumber = 42UL }, new() { SequenceNumber = 44UL }];
        _storedJob = for_Observer.given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        _storedJob.Request = ((RetryFailedPartitionRequest)_storedJob.Request) with { FromSequenceNumber = 44UL };
        HasOutstandingJobs(_storedJob);
        _jobsManager.Resume(_storedJob.Id).Returns(true);
    }

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] async Task should_not_resume_the_stored_job() => await _jobsManager.DidNotReceive().Resume(_storedJob.Id);
    [Fact] async Task should_drop_the_stored_job() => await _jobsManager.Received(1).Delete(_storedJob.Id);
    [Fact] void should_start_one_job() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());

    [Fact]
    void should_start_from_the_first_failed_event() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
        Arg.Is<RetryFailedPartitionRequest>(request => request.Key == _failure.Partition && request.FromSequenceNumber == (EventSequenceNumber)42UL));
}
