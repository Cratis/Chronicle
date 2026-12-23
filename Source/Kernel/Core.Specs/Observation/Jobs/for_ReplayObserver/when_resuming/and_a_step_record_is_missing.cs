// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

[PerFactSpecificationLifecycle]
public class and_a_step_record_is_missing : given.an_interrupted_replay
{
    [Fact]
    async Task should_resume_without_clearing_when_a_step_may_have_completed()
    {
        await ArrangeInterruptedReplay(JobStatus.StartingSteps);
        var state = _stateStorage.State;
        var remaining = state.StepPlan!.Single();
        state.StepPlan = [remaining, remaining with { Id = JobStepId.New() }];
        state.Progress.TotalSteps = 2;

        var result = await _job.Resume();

        result.IsSuccess.ShouldBeTrue();
        await _replayServiceClient.Received(1).ResumeReplayFor(ReplayDetails);
        await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
        await _step.Received(1).Start(Arg.Any<GrainId>());
    }
}
