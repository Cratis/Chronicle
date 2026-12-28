// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_stopped;

public class and_replay_has_started : given.a_replay_observer_job
{
    void Establish()
    {
        _stateStorage.State.Progress.TotalSteps = 2;
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Status = JobStatus.Stopped;
        await _job.StopForTesting();
    }

    [Fact] void should_not_abandon_the_replay() => _replayServiceClient.DidNotReceive().AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] void should_not_end_the_replay() => _replayServiceClient.DidNotReceive().EndReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_not_cancel_the_replay() => await _observer.DidNotReceive().ReplayCancelled(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_not_report_replayed() => _observer.DidNotReceive().Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
}
