// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_watchdog_runs_while_the_replay_in_its_place_starts : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _answer = new();
    bool _heldWhileStarting;
    bool _failedWhileStarting;

    void Establish() => _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>()).Returns(_ => _answer.Task);

    async Task Because()
    {
        await LoseTheCatchUpAndRoute();
        var settling = _silo.TimerRegistry.FireAllAsync();
        await _observer.RunWatchdogAsync();
        _heldWhileStarting = Stored.ReplayingPartitions.Contains(_waitingPartition);
        _failedWhileStarting = Failed.Any();
        _answer.SetResult(StoreJob(Replays.Single()));
        await settling;
    }

    [Fact] void should_keep_the_partition_held() => _heldWhileStarting.ShouldBeTrue();
    [Fact] void should_not_fail_the_partition() => _failedWhileStarting.ShouldBeFalse();
    [Fact] void should_start_one_replay() => Replays.Count().ShouldEqual(1);
}
