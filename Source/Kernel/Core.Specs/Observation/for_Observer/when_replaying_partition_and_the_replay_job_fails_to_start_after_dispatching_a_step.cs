// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_partition_and_the_replay_job_fails_to_start_after_dispatching_a_step : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    ImmutableList<JobState> _jobs = ImmutableList<JobState>.Empty;

    void Establish()
    {
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(_jobs)));

        // How far the job got can not be read, so it is not known what its step delivered.
        _jobStorage.Read<JobStateWithLastHandledEvent>(Arg.Any<JobId>()).Returns(Catch<JobStateWithLastHandledEvent, JobError>.FromError(JobError.NotFound));
        ReplayJobStartFails(StartJobError.Unknown, request => _jobs = [new JobState { Id = JobId.New(), Status = JobStatus.Failed, Request = request, StatusChanges = [new() { Status = JobStatus.StartingSteps }] }]);
    }

    Task Because() => _observer.ReplayPartition(_partition);

    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_start_a_catch_up() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
