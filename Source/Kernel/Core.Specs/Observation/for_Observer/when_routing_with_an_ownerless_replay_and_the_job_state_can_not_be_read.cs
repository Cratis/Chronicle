// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_and_the_job_state_can_not_be_read : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId)];

    void Establish() => _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(Task.FromResult<Catch<JobStateWithLastHandledEvent, Cratis.Choreography.Storage.Jobs.JobError>>(new InvalidOperationException("Unreadable")));

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
}
