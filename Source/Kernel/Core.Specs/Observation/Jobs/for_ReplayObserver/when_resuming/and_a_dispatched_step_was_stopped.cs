// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

[PerFactSpecificationLifecycle]
public class and_a_dispatched_step_was_stopped : given.an_interrupted_replay
{
    [Fact]
    async Task should_resume_without_clearing()
    {
        await ArrangeInterruptedReplay(JobStatus.Stopped);
        _stateStorage.State.StatusChanges.Add(new() { Status = JobStatus.StartingSteps });
        _stateStorage.State.StatusChanges.Add(new() { Status = JobStatus.Stopped });
        var step = _storedSteps.Single();
        step.StatusChanges.Add(new() { Status = JobStepStatus.Scheduled });
        step.StatusChanges.Add(new() { Status = JobStepStatus.Stopped });
        step.Status = JobStepStatus.Stopped;

        var result = await _job.Resume();

        result.IsSuccess.ShouldBeTrue();
        await _replayServiceClient.Received(1).ResumeReplayFor(ReplayDetails);
        await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
    }
}
