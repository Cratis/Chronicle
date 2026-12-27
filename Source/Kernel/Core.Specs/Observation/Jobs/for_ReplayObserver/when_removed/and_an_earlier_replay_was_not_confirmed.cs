// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_an_earlier_replay_was_not_confirmed : given.a_replay_observer_job
{
    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        GivenEarlierReplays(UnconfirmedReplay(3));
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_abandon_the_replay() => _replayServiceClient.Received(1).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_release_the_observer() => await _observer.DidNotReceive().ReplayCancelled(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
