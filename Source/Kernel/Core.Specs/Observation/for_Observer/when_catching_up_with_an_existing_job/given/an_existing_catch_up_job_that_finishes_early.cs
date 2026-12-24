// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_with_an_existing_job.given;

/// <summary>
/// The job reports back while the catch-up that takes it over still waits, before the claim is recorded.
/// </summary>
public abstract class an_existing_catch_up_job_that_finishes_early : for_Observer.given.an_observer_with_subscription
{
    protected readonly JobId _existingJob = JobId.New();
    protected ObserverWideClaim? _claimLeft;
    protected bool _nextRegistered;
    readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected abstract JobStatus ExistingStatus { get; }

    void Establish() => _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult<IImmutableList<JobState>>(
        ImmutableList.Create(new JobState
        {
            Id = _existingJob,
            Status = ExistingStatus,
            Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, EventSequenceNumber.First, [])
        })));

    protected Task<T> Reached<T>(Task<T> held)
    {
        _reached.TrySetResult();
        return held;
    }

    protected async Task FinishTheJobBeforeTheCatchUpContinues(Action continueCatchUp)
    {
        var limit = TimeSpan.FromSeconds(5);
        var catchUp = _observer.CatchUp();
        await _reached.Task.WaitAsync(limit, TimeProvider.System);
        await _observer.CaughtUp(_existingJob, 5UL, 5UL).WaitAsync(limit, TimeProvider.System);
        continueCatchUp();
        await catchUp.WaitAsync(limit, TimeProvider.System);

        // Any write copies the claims into the state.
        await _observer.PartitionCaughtUp("another-partition", 5UL);
        _claimLeft = _stateStorage.State.ObserverWideClaim;

        // A job without an epoch is what a catch-up starts when its claim can not be stored.
        _nextRegistered = await _observer.RegisterCatchingUpPartitions(JobId.New(), null, ["waiting-partition"]);
    }
}
