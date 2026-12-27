// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// Completes the job for real, since a job that completed successfully is otherwise removed from storage.
/// </summary>
public class and_the_last_step_of_a_replay_after_an_unconfirmed_one_succeeded : given.a_running_reactor_replay
{
    JobStateWithLastHandledEvent _unconfirmed;
    bool _mayBeLive;

    protected override ObserverType ObserverTypeToReplay => ObserverType.Reducer;

    void Establish()
    {
        _unconfirmed = UnconfirmedReplay(3);
        GivenEarlierReplays(_unconfirmed);
    }

    async Task Because()
    {
        await Succeed(0);
        _mayBeLive = FailedReplays.MayHaveLeftTheirReadModelLive([_unconfirmed, _stateStorage.State], _request.ObserverKey, DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact] void should_put_its_read_model_in_place() => _replayServiceClient.Received(1).EndReplayFor(Arg.Any<ObserverDetails>());
    [Fact] void should_let_a_later_replay_see_that_the_read_model_of_the_unconfirmed_one_is_not_live() => _mayBeLive.ShouldBeFalse();
}
