// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

/// <summary>
/// An earlier version stored both the failure and the retry job.
/// </summary>
public class and_the_failure_and_its_stopped_job_have_no_token : given.an_observer_with_a_failed_partition
{
    JobState _stored;

    void Establish()
    {
        _failure.RetryStart = null;
        _stored = for_Observer.given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        _stored.Request = ((RetryFailedPartitionRequest)_stored.Request) with { RecoveryToken = null };
        HasOutstandingJobs(_stored);
        _jobsManager.Resume(_stored.Id).Returns(true);
    }

    async Task Because() => await _observer.TryStartRecoverJobForFailedPartition(Partition);

    [Fact] async Task should_resume_the_stored_job() => await _jobsManager.Received(1).Resume(_stored.Id);
    [Fact] async Task should_not_drop_the_stored_job() => await _jobsManager.DidNotReceive().Delete(_stored.Id);
    [Fact] async Task should_not_start_another_job() => await _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
}
