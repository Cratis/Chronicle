// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_the_ownership_read_succeeds_on_retry : given.a_replay_observer_job
{
    async Task Because()
    {
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _stateStorage.State.Progress.TotalSteps = 1;
        await _job.Start(_request);
        var ownedState = await _observer.GetState();
        _observer.GetState().Returns(Task.FromException<ObserverState>(new InvalidOperationException()), Task.FromResult(ownedState));
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] async Task should_cancel_after_verifying_ownership()
    {
        await _replayServiceClient.Received(1).AbandonReplayFor(Arg.Is<ObserverDetails>(observer => observer.ReplayJobId == _jobId.Value));
        await _observer.Received(1).ReplayCancelled(Arg.Any<ulong?>(), _jobId);
    }
}
