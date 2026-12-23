// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

[PerFactSpecificationLifecycle]
public class and_the_clear_was_marked_before_dispatch : given.an_interrupted_replay
{
    [Fact]
    async Task should_dispatch_without_clearing_again()
    {
        await ArrangeInterruptedReplay(JobStatus.StartingSteps);
        _stateStorage.State.ReplayTargetCleared = true;

        var result = await _job.Resume();

        result.IsSuccess.ShouldBeTrue();
        await _replayServiceClient.Received(1).ResumeReplayFor(ReplayDetails);
        await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
        await _step.Received(1).Start(Arg.Any<GrainId>());
    }
}
