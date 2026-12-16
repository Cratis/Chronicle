// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_fast_forwarding;

/// <summary>
/// A catch-up worker that is still draining holds its partition. Releasing the hold while it runs would let live delivery race it.
/// </summary>
public class and_a_catch_up_job_cannot_be_stopped : given.an_observer_with_subscription
{
    Exception _error;
    JobId _jobId;

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL };
        _stateStorage.State.CatchingUpPartitions.Add("partition");
        _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));

        var job = new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Running,
            Request = new CatchUpObserverRequest(_observerKey, ObserverType.Projection, 5UL, [EventType.Unknown])
        };
        _jobId = job.Id;
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult(Catch<IImmutableList<JobState>>.Success(ImmutableList.Create(job))));
        _jobsManager.Stop(job.Id).Returns(Result<StopJobError>.Failed(StopJobError.CouldNotPersistStop));
    }

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _observer.FastForward());

    [Fact] void should_try_to_stop_the_job() => _jobsManager.Received().Stop(_jobId);
    [Fact] void should_not_delete_the_job() => _jobsManager.DidNotReceive().Delete(Arg.Any<JobId>());
    [Fact] void should_refuse_rather_than_release_the_holds() => _error.ShouldNotBeNull();
    [Fact] async Task should_keep_the_partition_held() => (await _observer.GetState()).CatchingUpPartitions.ShouldContain((Key)"partition");
    [Fact] void should_not_move_the_observer() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual<EventSequenceNumber>(5UL);
}
