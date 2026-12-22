// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_a_newer_replay_holds_the_observer : given.a_replay_observer_job
{
    void Establish()
    {
        _request = _request with { OwnershipEpoch = 6 };
        _stateStorage.State.Progress.TotalSteps = 1;
    }

    async Task Because()
    {
        await _job.Start(_request);
        _observer.GetState().Returns(ObserverState.Empty with { ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, null, new(7), EventSequenceNumber.First, []) });
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_not_abandon_the_newer_replay() => _replayServiceClient.DidNotReceive().AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] void should_not_end_the_replay() => _replayServiceClient.DidNotReceive().EndReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_notify_the_observer() => await _observer.DidNotReceive().ReplayCancelled(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
