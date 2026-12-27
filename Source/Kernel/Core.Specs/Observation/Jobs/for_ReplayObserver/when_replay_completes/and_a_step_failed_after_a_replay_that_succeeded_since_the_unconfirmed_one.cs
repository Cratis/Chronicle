// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// The replay in between can have put its read model in place without the observer storing where it ended, so its success proves nothing.
/// </summary>
public class and_a_step_failed_after_a_replay_that_succeeded_since_the_unconfirmed_one : given.a_replay_observer_job
{
    Exception _error;

    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        GivenEarlierReplays(UnconfirmedReplay(9), PromotedReplay(3));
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
