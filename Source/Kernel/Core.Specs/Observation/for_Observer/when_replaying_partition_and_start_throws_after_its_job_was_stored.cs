// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_partition_and_start_throws_after_its_job_was_stored : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    ImmutableList<JobState> _jobs = ImmutableList<JobState>.Empty;
    Exception _exception;

    void Establish()
    {
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(_jobs)));
        _jobsManager
            .Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(call =>
            {
                _jobs = [new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = call.Arg<ReplayObserverPartitionRequest>() }];
                return Task.FromException<Result<JobId, StartJobError>>(new TimeoutException());
            });
    }

    async Task Because() => _exception = await Cratis.Specifications.Catch.Exception(() => _observer.ReplayPartition(_partition));

    [Fact] void should_still_throw() => _exception.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_start_a_catch_up() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
