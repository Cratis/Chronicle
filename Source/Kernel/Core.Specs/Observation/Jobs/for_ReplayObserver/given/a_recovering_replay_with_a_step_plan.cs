// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Jobs.Stages;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.given;

public class a_recovering_replay_with_a_step_plan : a_replay_observer_job
{
    protected JobStepState _preparedStep;
    protected IJobStepPlanStorage _stepPlanStorage;

    protected override void ConfigureSilo()
    {
        _stepPlanStorage = Substitute.For<IJobStepPlanStorage>();
        var jobsStorage = Substitute.For<IJobsStorage>();
        jobsStorage.GetFor(_jobKey.Scope, _jobKey.Namespace).Returns(new JobsStorage(_jobStorage, _jobStepStorage) { StepPlans = _stepPlanStorage });
        _silo.AddService(jobsStorage);
    }

    protected void StoreSteps(params JobStepState[] steps) => _jobStepStorage.GetForJob(_jobId)
        .Returns(Catch<IImmutableList<JobStepState>>.Success(steps.ToImmutableList()));

    void Establish()
    {
        _stateStorage.State.Request = _request;
        _stateStorage.State.Status = JobStatus.StartingSteps;
        _observer.IsSubscribed().Returns(true);
        _observer.GetState().Returns(ObserverState.Empty with { RunningState = ObserverRunningState.Replaying, IsReplaying = true });
        var stepId = JobStepId.New();
        _stateStorage.State.StepPlan = [new(stepId, typeof(IHandleEventsForObserver), JobStepStage.First, string.Empty, string.Empty)];
        _preparedStep = new() { Id = new(_jobId, stepId), IsPrepared = true };
        StoreSteps(_preparedStep);
        _observer.ClearReceivedCalls();
    }
}
