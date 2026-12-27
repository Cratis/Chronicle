// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

public class and_finalization_fails : given.a_replay_observer_job
{
    Exception _error;

    void Establish()
    {
        _stateStorage.State.LastHandledEventSequenceNumber = 42UL;
        _stateStorage.State.HandledAllEvents = true;
        _stateStorage.State.Progress.TotalSteps = 1;
        _stateStorage.State.Progress.SuccessfulSteps = 1;
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _replayServiceClient.EndReplayFor(Arg.Any<ObserverDetails>()).Returns(Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.Unknown)));
    }

    async Task Because()
    {
        await _job.Start(_request);
        _error = await Catch.Exception(_job.CompleteForTesting);
        await _job.CompletionNotification;
    }

    [Fact] void should_fail_the_job() => _error.ShouldNotBeNull();
    [Fact] void should_tell_how_to_replay_sooner() => (_error?.Message ?? string.Empty).ShouldContain("replay the observer");
    [Fact] void should_try_to_finish_the_replay_three_times() => _replayServiceClient.Received(3).EndReplayFor(Arg.Any<ObserverDetails>());
    [Fact] void should_abandon_the_replay() => _replayServiceClient.Received(1).AbandonReplayFor(Arg.Any<ObserverDetails>());
    [Fact] async Task should_hold_the_observer() => await _observer.DidNotReceive().ReleaseRefusedReplay(Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_not_move_the_observer_past_the_replayed_events() => _observer.DidNotReceive().Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
    [Fact] void should_not_report_a_successful_replay() => _observer.DidNotReceive().ReplayedSuccessfullySince(Arg.Any<EventSequenceNumber>(), Arg.Any<IReadOnlyDictionary<Key, EventSequenceNumber>>(), Arg.Any<EventType[]>(), Arg.Any<DateTimeOffset>(), Arg.Any<ulong?>(), Arg.Any<JobId>());
}
