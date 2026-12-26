// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A replay that failed to start leaves catch-up reports to route the observer. Once a replay is started again, it owns
/// the position from the moment it is being started, so a catch-up report may not move it any more.
/// </summary>
public class when_replaying_again_after_starting_the_replay_job_failed : given.an_observer_with_subscription
{
    static readonly JobId _replayJob = JobId.New();
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _secondStart = new();
    Exception? _firstError;
    JobId _startedJob = JobId.NotSet;
    ObserverRunningState _runningStateBetween;
    ObserverRunningState _runningStateWhileStarting;
    ObserverRunningState _runningStateWhileReplaying;
    EventSequenceNumber _lastHandledBefore;
    EventSequenceNumber _lastHandledWhileStarting;
    EventSequenceNumber _lastHandledWhileReplaying;
    bool _wasStarting;

    void Establish() =>
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(
                _ => Task.FromException<Result<JobId, StartJobError>>(new InvalidOperationException("Starting the replay job failed")),
                _ => _secondStart.Task);

    async Task Because()
    {
        _firstError = await Cratis.Specifications.Catch.Exception(_observer.Replay);
        await _observer.CaughtUp(JobId.New(), 1UL);
        _runningStateBetween = _stateStorage.State.RunningState;

        var replay = _observer.Replay();
        _lastHandledBefore = _stateStorage.State.LastHandledEventSequenceNumber;
        await _observer.CaughtUp(JobId.New(), 90UL, 90UL);
        _wasStarting = !replay.IsCompleted;
        _runningStateWhileStarting = _stateStorage.State.RunningState;
        _lastHandledWhileStarting = _stateStorage.State.LastHandledEventSequenceNumber;

        _secondStart.SetResult(Result<JobId, StartJobError>.Success(_replayJob));
        _startedJob = await replay;
        await _observer.CaughtUp(JobId.New(), 91UL, 91UL);
        _runningStateWhileReplaying = _stateStorage.State.RunningState;
        _lastHandledWhileReplaying = _stateStorage.State.LastHandledEventSequenceNumber;
    }

    [Fact] void should_fail_the_first_replay_request() => _firstError.ShouldNotBeNull();
    [Fact] void should_be_observing_between_the_replays() => _runningStateBetween.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_have_received_a_report_while_the_replay_was_starting() => _wasStarting.ShouldBeTrue();
    [Fact] void should_stay_replaying_while_the_replay_is_starting() => _runningStateWhileStarting.ShouldEqual(ObserverRunningState.Replaying);
    [Fact] void should_not_move_the_last_handled_event_while_the_replay_is_starting() => _lastHandledWhileStarting.ShouldEqual(_lastHandledBefore);
    [Fact] void should_start_the_replay_job() => _startedJob.ShouldEqual(_replayJob);
    [Fact] void should_stay_replaying_once_the_replay_has_started() => _runningStateWhileReplaying.ShouldEqual(ObserverRunningState.Replaying);
    [Fact] void should_not_move_the_last_handled_event_once_the_replay_has_started() => _lastHandledWhileReplaying.ShouldEqual(_lastHandledBefore);
}
