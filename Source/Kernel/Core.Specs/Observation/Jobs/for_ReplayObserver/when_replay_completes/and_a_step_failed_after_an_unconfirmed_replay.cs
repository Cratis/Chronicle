// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_a_step_failed_after_an_unconfirmed_replay : given.a_replay_observer_job
{
    Exception _error;

    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        GivenEarlierReplays(EarlierReplay(9, JobStatus.CompletedSuccessfully), UnconfirmedReplay(3));
    }

    async Task Because()
    {
        await _job.Start(_request);
        _error = await Catch.Exception(_job.CompleteForTesting);
        await _job.CompletionNotification;
    }

    [Fact] void should_abandon_the_replay() => _replayServiceClient.Received(1).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_release_the_observer() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_let_the_next_replay_see_that_the_promotion_is_still_not_confirmed() => ReplayCouldNotBeEnded.IsPromotionNotConfirmed(_error.GetAllMessages()).ShouldBeTrue();
}
