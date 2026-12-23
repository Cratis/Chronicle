// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

/// <summary>
/// The claim starts right after the last handled event, but before the cursor, so events can be missing in between.
/// </summary>
public class and_a_replay_of_the_observer_is_refused : given.an_observer_with_a_stored_catch_up_hold
{
    bool _replaying;
    bool _heldAfterTheRefusal;

    async Task Establish()
    {
        await RestoreStoredHold(_seededPosition);
        await _observer.TransitionTo<Routing>();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 105UL };
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await _observer.Replay();
        _replaying = _stateStorage.State.IsReplaying;
    }

    async Task Because()
    {
        await _observer.ReleaseRefusedReplay();
        _heldAfterTheRefusal = _stateStorage.State.CatchingUpPartitions.Contains(_partition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_refuse_a_running_replay() => _replaying.ShouldBeTrue();
    [Fact] void should_keep_the_partition_held() => _heldAfterTheRefusal.ShouldBeTrue();
    [Fact] void should_record_the_partition_as_failed() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();
}
