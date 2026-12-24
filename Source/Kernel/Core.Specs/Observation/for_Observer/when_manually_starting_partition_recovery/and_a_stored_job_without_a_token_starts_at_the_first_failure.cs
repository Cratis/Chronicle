// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

/// <summary>
/// A failure and a stopped job stored by an earlier version have no token. The job covers every failed event, so it can go on.
/// </summary>
public class and_a_stored_job_without_a_token_starts_at_the_first_failure : given.an_observer_with_a_failed_partition
{
    JobState _storedJob;

    void Establish()
    {
        _failure.Attempts = [new() { SequenceNumber = 42UL }, new() { SequenceNumber = 44UL }];
        _storedJob = for_Observer.given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        _storedJob.Request = ((RetryFailedPartitionRequest)_storedJob.Request) with { FromSequenceNumber = 42UL };
        HasOutstandingJobs(_storedJob);
        _jobsManager.Resume(_storedJob.Id).Returns(true);
    }

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] async Task should_resume_the_stored_job() => await _jobsManager.Received(1).Resume(_storedJob.Id);
    [Fact] async Task should_keep_the_stored_job() => await _jobsManager.DidNotReceive().Delete(_storedJob.Id);
    [Fact] void should_not_start_another_job() => _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
}
