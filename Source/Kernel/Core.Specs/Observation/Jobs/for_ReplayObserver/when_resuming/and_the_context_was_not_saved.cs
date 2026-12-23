// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

[PerFactSpecificationLifecycle]
public class and_the_context_was_not_saved : given.an_interrupted_replay
{
    [Theory]
    [InlineData(JobStatus.PreparingSteps)]
    [InlineData(JobStatus.StartingSteps)]
    public async Task should_begin_replay_before_dispatching_the_step(JobStatus status)
    {
        await ArrangeInterruptedReplay(status);
        var began = false;
        var beganBeforeDispatch = false;
        _replayServiceClient.BeginReplayFor(ReplayDetails).Returns(_ =>
        {
            began = true;
            return Task.CompletedTask;
        });
        _step.Start(Arg.Any<GrainId>()).Returns(_ =>
        {
            beganBeforeDispatch = began;
            return Task.FromResult(Result<StartJobStepError>.Success());
        });

        var result = await _job.Resume();

        result.IsSuccess.ShouldBeTrue();
        beganBeforeDispatch.ShouldBeTrue();
        await _replayServiceClient.DidNotReceive().ResumeReplayFor(Arg.Any<ObserverDetails>());
    }
}
