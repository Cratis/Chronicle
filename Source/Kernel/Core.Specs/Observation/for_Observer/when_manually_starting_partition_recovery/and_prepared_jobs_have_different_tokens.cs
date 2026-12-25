// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_prepared_jobs_have_different_tokens : given.an_observer_with_a_failed_partition
{
    JobState _outdated;
    JobState _current;

    void Establish()
    {
        var token = Guid.NewGuid();
        _failure.RetryStart = new(1UL, token);
        _outdated = for_Observer.given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        _outdated.Request = ((RetryFailedPartitionRequest)_outdated.Request) with { RecoveryToken = Guid.NewGuid() };
        _current = for_Observer.given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        _current.Request = ((RetryFailedPartitionRequest)_current.Request) with { RecoveryToken = token };
        HasOutstandingJobs(_outdated, _current);
        _jobsManager.Resume(_current.Id).Returns(true);
    }

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] async Task should_drop_the_outdated_job() => await _jobsManager.Received(1).Delete(_outdated.Id);
    [Fact] async Task should_not_resume_the_outdated_job() => await _jobsManager.DidNotReceive().Resume(_outdated.Id);
    [Fact] async Task should_resume_the_current_job_without_being_blocked_by_the_outdated_job() => await _jobsManager.Received(1).Resume(_current.Id);
}
