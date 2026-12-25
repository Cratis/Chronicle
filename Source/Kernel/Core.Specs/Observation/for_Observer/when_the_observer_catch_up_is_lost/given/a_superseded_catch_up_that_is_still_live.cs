// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost.given;

/// <summary>
/// Another catch-up has taken the claim, because the jobs could not be read when the observer was routed. The first one is still live.
/// </summary>
public class a_superseded_catch_up_that_is_still_live : a_partition_waiting_for_the_observer_catch_up
{
    CatchUpObserverRequest _request;

    protected bool IsHeld => _stateStorage.State.CatchingUpPartitions.Contains(_waitingPartition);
    protected int StepReads => _jobStepStorage.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IJobStepStorage.GetForJob));

    async Task Establish()
    {
        _request = new CatchUpObserverRequest(_observerKey, _definitionStorage.State.Type, _waitingEvent, [event_type])
        {
            OwnershipEpoch = _stateStorage.State.ObserverWideClaim!.Epoch.Value
        };
        await DeliverLaterEventOfAnotherPartition();
    }

    protected void HasUnfinishedSteps(params JobStepState[] steps) =>
        _jobStepStorage.GetForJob(_catchUpJob, Arg.Any<JobStepStatus[]>()).Returns(Catch<IImmutableList<JobStepState>>.Success([.. steps]));

    /// <summary>
    /// Lets another catch-up take the claim and conclude, and routes the observer after that.
    /// </summary>
    /// <param name="status">The status of the first catch-up.</param>
    /// <param name="jobsCanBeReadAtTheConclusion">Whether the conclusion can settle the hold; otherwise the routing is the first that can.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task SupersedeTheCatchUp(JobStatus status, bool jobsCanBeReadAtTheConclusion = false)
    {
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Catch<IImmutableList<JobState>>.Failed(new IOException("The job storage is unavailable")));
        await LoseTheCatchUpAndRoute();
        if (jobsCanBeReadAtTheConclusion) ListsTheCatchUp(status);
        await ConcludeAnotherCatchUp();
        ListsTheCatchUp(status);
        await _observer.TransitionTo<Routing>();
        _jobStepStorage.ClearReceivedCalls();
    }

    protected void ListsTheCatchUp(JobStatus status) => Lists(new JobState { Id = _catchUpJob, Status = status, Request = _request, Created = DateTimeOffset.UtcNow });

    protected void Lists(params JobState[] jobs) =>
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Catch<IImmutableList<JobState>>.Success([.. jobs]));

    protected Task Settle() => _silo.TimerRegistry.FireAllAsync();
}
