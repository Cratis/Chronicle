// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_projection_replay_that_stopped_partway : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override ObserverType TypeOfObserver => ObserverType.Projection;

    protected override IEnumerable<JobState> StoredJobs =>
        [new JobState { Id = _jobId, Status = JobStatus.Failed, Request = ReplayRequest(), StatusChanges = [new() { Status = JobStatus.StartingSteps }] }];

    void Establish()
    {
        _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(Task.FromResult<Catch<JobStateWithLastHandledEvent, Cratis.Choreography.Storage.Jobs.JobError>>(
            new JobStateWithLastHandledEvent { Id = _jobId, LastHandledEventSequenceNumber = 47UL }));
        _jobStepStorage.GetForJob(_jobId).Returns(Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(ImmutableList<JobStepState>.Empty)));
    }

    Task Because() => RouteAndRepair();

    [Fact] void should_fail_the_partition_after_the_checkpoint() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)48UL);
    [Fact] void should_keep_the_replay_epoch_on_the_failure() => Failed.Single().ReplayEpoch.ShouldEqual(new(_jobId.Value));
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
