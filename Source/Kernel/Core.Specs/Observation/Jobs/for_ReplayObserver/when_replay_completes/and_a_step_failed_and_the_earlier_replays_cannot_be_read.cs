// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_a_step_failed_and_the_earlier_replays_cannot_be_read : given.a_replay_observer_job
{
    Exception _error;

    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        GivenEarlierReplaysCannotBeRead();
    }

    async Task Because()
    {
        await _job.Start(_request);
        _error = await Catch.Exception(_job.CompleteForTesting);
        await _job.CompletionNotification;
    }

    [Fact] void should_fail_the_job() => _error.ShouldBeOfExactType<ReplayCouldNotBeEnded>();
    [Fact] void should_let_the_next_replay_see_that_a_promotion_may_not_be_confirmed() => ReplayCouldNotBeEnded.IsPromotionNotConfirmed(_error.GetAllMessages()).ShouldBeTrue();
    [Fact] async Task should_not_release_the_observer() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
