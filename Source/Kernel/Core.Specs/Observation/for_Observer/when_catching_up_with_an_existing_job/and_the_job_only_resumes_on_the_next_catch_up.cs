// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_with_an_existing_job;

/// <summary>
/// The first catch-up gets no job, because the stopped job refuses to resume. It had reached its
/// steps, so it is kept. It has no epoch, so only its id can tie it to a claim.
/// </summary>
public class and_the_job_only_resumes_on_the_next_catch_up : for_Observer.given.an_observer_with_subscription
{
    readonly JobId _stoppedJob = JobId.New();
    ObserverWideClaim? _claimWithoutJob;
    ObserverWideClaim? _claimWithJob;
    bool _registered;

    void Establish()
    {
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult<IImmutableList<JobState>>(
            ImmutableList.Create(new JobState
            {
                Id = _stoppedJob,
                Status = JobStatus.Stopped,
                Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, EventSequenceNumber.First, []),
                Progress = new JobProgress { TotalSteps = 1 },
                StatusChanges = [new JobStatusChanged { Status = JobStatus.StartingSteps, Occurred = DateTimeOffset.UtcNow }]
            })));
        _jobsManager.Resume(_stoppedJob).Returns(false, true);
    }

    async Task Because()
    {
        await _observer.CatchUp();

        // Any write copies the claims into the state.
        await _observer.PartitionCaughtUp("another-partition", 5UL);
        _claimWithoutJob = _stateStorage.State.ObserverWideClaim;

        await _observer.CatchUp();
        _registered = await _observer.RegisterCatchingUpPartitions(_stoppedJob, null, ["waiting-partition"]);
        _claimWithJob = _stateStorage.State.ObserverWideClaim;
    }

    [Fact] void should_not_leave_a_claim_when_no_job_was_acquired() => _claimWithoutJob.ShouldBeNull();
    [Fact] async Task should_ask_for_the_job_to_be_resumed_again() => await _jobsManager.Received(2).Resume(_stoppedJob);
    [Fact] void should_let_the_job_register_its_partitions() => _registered.ShouldBeTrue();
    [Fact] void should_claim_the_observer_for_the_job() => _claimWithJob!.Job.ShouldEqual(_stoppedJob);
}
