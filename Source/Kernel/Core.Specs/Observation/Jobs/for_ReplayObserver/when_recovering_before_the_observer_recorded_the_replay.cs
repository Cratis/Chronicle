// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

[PerFactSpecificationLifecycle]
public class when_recovering_before_the_observer_recorded_the_replay : given.a_recovering_replay_with_a_step_plan
{
    ObserverState _observerState;
    JobStatus _statusWhenAskedToReplay;
    bool _observerEntersReplay = true;

    void Establish()
    {
        _observerState = ObserverState.Empty with { RunningState = ObserverRunningState.Active };
        _observer.GetState().Returns(_ => _observerState);
        _observer.Replay().Returns(_ =>
        {
            _statusWhenAskedToReplay = _stateStorage.State.Status;
            if (!_observerEntersReplay)
            {
                return Task.FromResult(JobId.NotSet);
            }

            _observerState = _observerState with { RunningState = ObserverRunningState.Replaying, IsReplaying = true };
            return Task.FromResult(_jobId);
        });
        _observer.ClearReceivedCalls();
    }

    [Fact]
    public async Task should_let_the_observer_record_the_replay_before_failing_the_job()
    {
        (await Catch.Exception(_job.ResumeForTesting)).ShouldBeOfExactType<InterruptedReplayMustStartAgain>();

        _statusWhenAskedToReplay.ShouldEqual(JobStatus.StartingSteps);
        _stateStorage.State.Status.ShouldEqual(JobStatus.Failed);
    }

    [Fact]
    public async Task should_keep_the_job_when_the_observer_does_not_enter_replay()
    {
        _observerEntersReplay = false;

        (await Catch.Exception(_job.ResumeForTesting)).ShouldBeOfExactType<ObserverDidNotEnterReplay>();

        _stateStorage.State.Status.ShouldEqual(JobStatus.StartingSteps);
    }

    [Fact]
    public async Task should_ask_the_observer_to_replay_and_keep_a_stopped_job()
    {
        _stateStorage.State.Status = JobStatus.Stopped;

        (await _job.CanResumeForTesting()).ShouldBeFalse();

        _stateStorage.State.Status.ShouldEqual(JobStatus.Stopped);
        await _observer.Received(1).Replay();
    }

    [Theory]
    [InlineData(JobStatus.Stopped)]
    [InlineData(JobStatus.StartingSteps)]
    public async Task should_keep_the_job_while_the_observer_is_still_entering_replay(JobStatus status)
    {
        _observerState = _observerState with { RunningState = ObserverRunningState.Replaying };
        _stateStorage.State.Status = status;

        if (status == JobStatus.Stopped)
        {
            (await _job.CanResumeForTesting()).ShouldBeFalse();
        }
        else
        {
            (await Catch.Exception(_job.ResumeForTesting)).ShouldBeOfExactType<ObserverDidNotEnterReplay>();
        }

        _stateStorage.State.Status.ShouldEqual(status);
        await _observer.DidNotReceive().Replay();
    }
}
