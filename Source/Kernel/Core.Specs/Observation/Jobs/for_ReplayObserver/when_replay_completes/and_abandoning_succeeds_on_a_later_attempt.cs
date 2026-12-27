// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_abandoning_succeeds_on_a_later_attempt : given.a_replay_observer_job
{
    void Establish()
    {
        _stateStorage.State.LastHandledEventSequenceNumber = 42UL;
        _stateStorage.State.HandledAllEvents = true;
        _stateStorage.State.Progress.TotalSteps = 1;
        _stateStorage.State.Progress.SuccessfulSteps = 0;
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _replayServiceClient.AbandonReplayFor(Arg.Any<ObserverDetails>()).Returns(Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.Unknown)), Task.CompletedTask);
    }

    async Task Because()
    {
        await _job.Start(_request);
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact] void should_abandon_the_replay_again() => _replayServiceClient.Received(2).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_release_the_observer_at_its_earlier_position() => await _observer.Received(1).ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_not_move_the_observer_past_the_replayed_events() => _observer.DidNotReceive().Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
}
