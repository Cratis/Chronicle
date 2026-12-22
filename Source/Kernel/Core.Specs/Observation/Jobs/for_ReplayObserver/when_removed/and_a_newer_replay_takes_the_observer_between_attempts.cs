// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_a_newer_replay_takes_the_observer_between_attempts : given.a_replay_observer_job
{
    bool _taken;

    void Establish()
    {
        _request = _request with { OwnershipEpoch = 6 };
        var current = ObserverState.Empty with { ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, _jobId, new(6), EventSequenceNumber.First, []) };
        var newer = current with { ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, null, new(7), EventSequenceNumber.First, []) };
        _observer.GetState().Returns(_ => _taken ? newer : current);
        _stateStorage.State.Progress.TotalSteps = 1;
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _replayServiceClient.AbandonReplayFor(Arg.Any<ObserverDetails>()).Returns(_ =>
        {
            _taken = true;
            return Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.Unknown));
        });
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_not_abandon_the_newer_replay() => _replayServiceClient.Received(1).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_notify_the_observer() => await _observer.DidNotReceive().ReplayCancelled(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
