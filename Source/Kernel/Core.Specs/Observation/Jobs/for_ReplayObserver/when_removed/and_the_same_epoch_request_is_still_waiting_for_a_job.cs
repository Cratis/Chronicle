// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_the_same_epoch_request_is_still_waiting_for_a_job : given.a_replay_observer_job
{
    const ulong WaitingEpoch = 6;

    void Establish()
    {
        _stateStorage.State.Request = _request with { OwnershipEpoch = WaitingEpoch };
        _stateStorage.State.Status = JobStatus.Removing;
        _observer.GetState().Returns(ObserverState.Empty with
        {
            IsReplaying = true,
            ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, JobId.NotSet, new(WaitingEpoch), EventSequenceNumber.First, [])
        });
    }

    async Task Because()
    {
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_not_abandon_the_replay() => _replayServiceClient.DidNotReceive().AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_report_cancellation() => await _observer.DidNotReceive().ReplayCancelled(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
