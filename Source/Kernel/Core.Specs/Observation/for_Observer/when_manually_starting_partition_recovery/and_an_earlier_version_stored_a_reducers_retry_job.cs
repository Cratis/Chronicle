// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_an_earlier_version_stored_a_reducers_retry_job : given.failures_from_an_earlier_version
{
    JobState _stored;

    void Establish()
    {
        GivenObserver(ObserverType.Reducer);
        _stored = for_Observer.given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        _stored.Request = ((RetryFailedPartitionRequest)_stored.Request) with { FromSequenceNumber = 50UL };
        HasOutstandingJobs(_stored);
        _jobsManager.Resume(_stored.Id).Returns(true);
    }

    async Task Because() => await _observer.TryStartRecoverJobForFailedPartition(Partition);

    [Fact] async Task should_resume_the_stored_job() => await _jobsManager.Received(1).Resume(_stored.Id);
    [Fact] async Task should_not_start_another_job() => await _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
}
