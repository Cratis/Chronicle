// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_its_read_model_was_put_in_place_but_the_earlier_replays_cannot_be_read : given.a_replay_observer_job
{
    void Establish() => GivenEarlierReplaysCannotBeRead();

    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_keep_the_job_as_proof() => _job.IsKeptAfterCompleted.ShouldBeTrue();
    [Fact] void should_not_abandon_the_replay() => _replayServiceClient.DidNotReceive().AbandonReplayFor(Arg.Any<ObserverDetails>());
}
