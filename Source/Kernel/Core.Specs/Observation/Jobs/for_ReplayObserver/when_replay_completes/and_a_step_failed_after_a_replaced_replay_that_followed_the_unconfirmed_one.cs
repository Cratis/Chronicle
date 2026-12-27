// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// A replay that finds that a newer one took over ends successfully, but puts nothing in place.
/// </summary>
public class and_a_step_failed_after_a_replaced_replay_that_followed_the_unconfirmed_one : given.a_replay_observer_job
{
    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        GivenEarlierReplays(UnconfirmedReplay(9), EarlierReplay(3, JobStatus.CompletedSuccessfully));
    }

    async Task Because()
    {
        await _job.Start(_request);
        await Catch.Exception(_job.CompleteForTesting);
        await _job.CompletionNotification;
    }

    [Fact] async Task should_not_release_the_observer() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
