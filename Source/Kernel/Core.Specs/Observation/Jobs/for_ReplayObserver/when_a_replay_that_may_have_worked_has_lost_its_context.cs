// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Projections.for_ProjectionsManager.given;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_a_replay_that_may_have_worked_has_lost_its_context : given.a_recovering_replay_with_a_step_plan
{
    [Theory]
    [InlineData(ObserverType.Projection, JobStatus.Stopped)]
    [InlineData(ObserverType.Reducer, JobStatus.Stopped)]
    [InlineData(ObserverType.Projection, JobStatus.Running)]
    [InlineData(ObserverType.Reducer, JobStatus.Running)]
    public async Task should_hold_without_resuming_or_recording_a_status_change(ObserverType observerType, JobStatus status)
    {
        _stateStorage.State.Request = _request with { ObserverType = observerType };
        _stateStorage.State.Status = status;
        _preparedStep.Status = JobStepStatus.Scheduled;
        var id = _request.ObserverKey.ObserverId.Value;
        if (observerType == ObserverType.Projection)
        {
            _eventStoreStorage.Projections.Has(id).Returns(true);
            _eventStoreStorage.Projections.Get(id).Returns(a_projections_manager_grain.CreateDefinition(id, "read-model"));
        }
        else
        {
            _eventStoreStorage.Reducers.Has(id).Returns(true);
            _eventStoreStorage.Reducers.Get(id).Returns(new ReducerDefinition(id, EventSequenceId.Log, [], "read-model", true, []));
        }
        _namespaceStorage.ReplayContexts.TryGet("read-model").Returns(GetContextError.NotFound);

        if (status == JobStatus.Stopped)
        {
            (await _job.CanResumeForTesting()).ShouldBeFalse();
        }
        else
        {
            (await Catch.Exception(_job.ResumeForTesting)).ShouldNotBeNull();
        }

        _stateStorage.State.Status.ShouldEqual(status);
        _stateStorage.State.StatusChanges.ShouldBeEmpty();
        _replayServiceClient.ReceivedCalls().ShouldBeEmpty();
    }
}
