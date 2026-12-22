// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_removed;

public class and_the_replay_was_running : given.a_replay_observer_job
{
    void Establish()
    {
        _stateStorage.State.LastHandledEventSequenceNumber = 42UL;
        _stateStorage.State.Progress.TotalSteps = 2;
        _stateStorage.State.Progress.SuccessfulSteps = 1;
        _stateStorage.State.Progress.StoppedSteps = 1;
    }

    async Task Because()
    {
        await _job.Start(_request);
        _stateStorage.State.Status = JobStatus.Removing;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_abandon_the_replay() => _replayServiceClient.Received(1).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] void should_not_end_the_replay() => _replayServiceClient.DidNotReceive().EndReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_notify_the_observer_of_the_cancellation() => await _observer.Received(1).ReplayCancelled(Arg.Any<ulong?>(), _jobId);
    [Fact] void should_not_report_replayed() => _observer.DidNotReceive().Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_not_report_replayed_successfully() => _observer.DidNotReceive().ReplayedSuccessfullySince(Arg.Any<EventSequenceNumber>(), Arg.Any<IReadOnlyDictionary<Key, EventSequenceNumber>>(), Arg.Any<EventType[]>(), Arg.Any<DateTimeOffset>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] async Task should_not_report_a_refusal() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
}
