// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_a_step_failed_after_a_replay_that_succeeded_since_the_unconfirmed_one : given.a_replay_observer_job
{
    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        GivenEarlierReplays(UnconfirmedReplay(9), EarlierReplay(3, JobStatus.CompletedSuccessfully));
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] async Task should_release_the_observer() => await _observer.Received(1).ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
