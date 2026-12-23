// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

[PerFactSpecificationLifecycle]
public class and_clearing_was_interrupted_after_saving_the_context : given.an_interrupted_replay
{
    [Fact]
    async Task should_begin_again_after_the_clear_did_not_finish()
    {
        await ArrangeInterruptedReplay(JobStatus.StartingSteps);
        _replayServiceClient.BeginReplayFor(ReplayDetails).Returns(
            _ => Task.FromException(new InvalidOperationException()),
            _ => Task.CompletedTask);

        var firstAttempt = await _job.Resume();

        firstAttempt.IsSuccess.ShouldBeFalse();
        await _step.DidNotReceive().Start(Arg.Any<GrainId>());
        var retry = await _job.Resume();
        retry.IsSuccess.ShouldBeTrue();
        await _replayServiceClient.Received(2).BeginReplayFor(ReplayDetails);
        await _replayServiceClient.DidNotReceive().ResumeReplayFor(Arg.Any<ObserverDetails>());
        await _step.Received(1).Start(Arg.Any<GrainId>());
    }
}
