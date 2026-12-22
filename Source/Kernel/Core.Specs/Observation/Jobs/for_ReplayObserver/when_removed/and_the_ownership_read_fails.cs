// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_the_ownership_read_fails : given.a_replay_observer_job
{
    async Task Because()
    {
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _stateStorage.State.Progress.TotalSteps = 1;
        await _job.Start(_request);
        _observer.GetState().Returns(_ => Task.FromException<ObserverState>(new InvalidOperationException()));
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] async Task should_keep_the_replay_intact()
    {
        await _replayServiceClient.DidNotReceive().AbandonReplayFor(Arg.Any<ObserverDetails>());
        await _observer.DidNotReceive().ReplayCancelled(Arg.Any<ulong?>(), Arg.Any<JobId>());
    }
}
