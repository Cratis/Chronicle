// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_recovering_before_any_step_started : given.a_recovering_replay_with_a_step_plan
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_fail_the_job_without_resuming_the_replay(bool stopped)
    {
        if (stopped)
        {
            _stateStorage.State.Status = JobStatus.Stopped;
            (await _job.CanResumeForTesting()).ShouldBeFalse();
        }
        else
        {
            (await Catch.Exception(_job.ResumeForTesting)).ShouldBeOfExactType<InterruptedReplayMustStartAgain>();
        }

        _stateStorage.State.Status.ShouldEqual(JobStatus.Failed);
        _stateStorage.State.StatusChanges.Select(change => change.Status).ShouldContainOnly(JobStatus.Failed);
        _observer.ReceivedCalls().ShouldBeEmpty();
        _replayServiceClient.ReceivedCalls().ShouldBeEmpty();
    }
}
