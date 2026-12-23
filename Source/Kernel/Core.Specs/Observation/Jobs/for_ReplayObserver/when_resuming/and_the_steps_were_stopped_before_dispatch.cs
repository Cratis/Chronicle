// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

[PerFactSpecificationLifecycle]
public class and_the_steps_were_stopped_before_dispatch : given.an_interrupted_replay
{
    [Fact]
    async Task should_begin_again()
    {
        await ArrangeInterruptedReplay(JobStatus.Stopped);
        _stateStorage.State.StatusChanges.Add(new() { Status = JobStatus.StartingSteps });
        _stateStorage.State.StatusChanges.Add(new() { Status = JobStatus.Stopped });
        var step = _storedSteps.Single();
        step.StatusChanges.Add(new() { Status = JobStepStatus.Stopped });
        step.Status = JobStepStatus.Stopped;

        var result = await _job.Resume();

        result.IsSuccess.ShouldBeTrue();
        await _replayServiceClient.Received(1).BeginReplayFor(ReplayDetails);
        await _replayServiceClient.DidNotReceive().ResumeReplayFor(Arg.Any<ObserverDetails>());
    }
}
