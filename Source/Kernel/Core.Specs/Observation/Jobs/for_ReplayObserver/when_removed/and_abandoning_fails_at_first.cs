// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_abandoning_fails_at_first : given.a_replay_observer_job
{
    int _calls;

    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 1;
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _replayServiceClient.AbandonReplayFor(Arg.Any<ObserverDetails>()).Returns(_ => ++_calls == 1
            ? Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.Unknown))
            : Task.CompletedTask);
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_abandon_the_replay_again() => _replayServiceClient.Received(2).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_release_the_observer_once_the_replay_is_abandoned() => await _observer.Received(1).ReplayCancelled(Arg.Any<ulong?>(), _jobId);
}
