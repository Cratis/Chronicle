// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_partition_replay_job_appears_after_its_start_answer_was_lost : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    ReplayObserverPartitionRequest _request;
    bool _heldBeforeJobWasStored;
    bool _heldWhenJobWasOutstanding;

    void Establish() => _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
        .Returns(call =>
        {
            _request = call.Arg<ReplayObserverPartitionRequest>();
            return Task.FromException<Result<JobId, StartJobError>>(new TimeoutException());
        });

    async Task Because()
    {
        await Cratis.Specifications.Catch.Exception(() => _observer.ReplayPartition(_partition));
        _heldBeforeJobWasStored = _stateStorage.State.ReplayingPartitions.Contains(_partition);

        var job = new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = _request };
        HasOutstandingJobs(job);
        await _observer.RunWatchdogAsync();
        _heldWhenJobWasOutstanding = _stateStorage.State.ReplayingPartitions.Contains(_partition);
        await _observer.PartitionReplayed(_partition, 44UL, 44UL, [], _request.OwnershipEpoch, job.Id);
    }

    [Fact] void should_keep_the_hold_while_the_job_is_missing() => _heldBeforeJobWasStored.ShouldBeTrue();
    [Fact] void should_keep_the_hold_while_the_job_is_outstanding() => _heldWhenJobWasOutstanding.ShouldBeTrue();
    [Fact] void should_release_the_hold_when_the_job_reports_completion() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
