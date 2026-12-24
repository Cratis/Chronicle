// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_that_lost_a_partition_replay_start_answer : an_observer_replaying_a_partition_from_a_held_back_event
{
    protected bool _heldBeforeRestart;

    void Establish() => _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
        .Returns(Task.FromException<Result<JobId, StartJobError>>(new TimeoutException()));

    protected async Task LoseStartAnswerAndRestart()
    {
        await Cratis.Specifications.Catch.Exception(() => _observer.ReplayPartition(_partition));
        _heldBeforeRestart = _stateStorage.State.ReplayingPartitions.Contains(_partition);

        // The shared cursor can be ahead of this partition's held-back position when the silo restarts.
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 50UL, NextEventSequenceNumber = 51UL };
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)50UL);
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        await _silo.TimerRegistry.FireAllAsync();
    }
}
