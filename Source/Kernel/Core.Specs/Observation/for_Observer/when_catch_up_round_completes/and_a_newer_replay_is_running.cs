// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_catch_up_round_completes;

/// <summary>
/// The first report of a catch-up reaches the observer only after a replay of the whole observer has started. The replay
/// owns the position and the partitions from then on, so the report may not move or release any of them.
/// </summary>
public class and_a_newer_replay_is_running : given.a_newer_catch_up_started_after_a_stale_one
{
    static readonly Key _partition = "held-partition";
    static readonly JobId _replayJob = JobId.New();
    EventSequenceNumber _nextDuringReplay;
    EventSequenceNumber _lastHandledDuringReplay;
    ObserverWideClaim? _replayClaim;
    ObserverRunningState _runningStateAfterReport;
    ObserverWideClaim? _claimAfterReport;
    EventSequenceNumber _nextAfterReport;
    EventSequenceNumber _lastHandledAfterReport;
    bool _registered;
    bool _heldAfterReport;

    void Establish() =>
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));

    async Task Because()
    {
        await StartNewerCatchUp();
        _registered = await _observer.RegisterCatchingUpPartitions(_newerJob, _newerClaim?.Epoch.Value, [_partition], false, true);
        await _observer.Replay();
        _replayClaim = _stateStorage.State.ObserverWideClaim;
        _nextDuringReplay = _stateStorage.State.NextEventSequenceNumber;
        _lastHandledDuringReplay = _stateStorage.State.LastHandledEventSequenceNumber;

        await _observer.CaughtUp(_newerJob, 90UL, 90UL);
        _runningStateAfterReport = _stateStorage.State.RunningState;
        _claimAfterReport = _stateStorage.State.ObserverWideClaim;
        _nextAfterReport = _stateStorage.State.NextEventSequenceNumber;
        _lastHandledAfterReport = _stateStorage.State.LastHandledEventSequenceNumber;
        _heldAfterReport = _stateStorage.State.CatchingUpPartitions.Contains(_partition);

        await _observer.Replayed(5UL, _replayClaim?.Epoch.Value, _replayJob);
    }

    [Fact] void should_have_registered_the_partition_before_the_replay() => _registered.ShouldBeTrue();
    [Fact] void should_have_given_the_replay_the_claim() => _replayClaim!.Holder.ShouldEqual(ClaimHolderKind.ObserverReplay);
    [Fact] void should_keep_replaying() => _runningStateAfterReport.ShouldEqual(ObserverRunningState.Replaying);
    [Fact] void should_keep_the_claim_of_the_replay() => _claimAfterReport.ShouldEqual(_replayClaim);
    [Fact] void should_not_move_the_next_event() => _nextAfterReport.ShouldEqual(_nextDuringReplay);
    [Fact] void should_not_move_the_last_handled_event() => _lastHandledAfterReport.ShouldEqual(_lastHandledDuringReplay);
    [Fact] void should_not_release_the_partition() => _heldAfterReport.ShouldBeTrue();
    [Fact] void should_apply_the_position_of_the_replay() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)5UL);
    [Fact] void should_hold_no_partition_after_the_replay() => _stateStorage.State.CatchingUpPartitions.ShouldBeEmpty();
    [Fact] async Task should_not_be_preparing_catch_up_after_the_replay() => (await _observer.IsPreparingCatchup()).ShouldBeFalse();
}
