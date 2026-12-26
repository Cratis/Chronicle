// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// The refused replay handled nothing, so the partition still needs its events from the waiting one on.
/// </summary>
public class and_a_replay_of_the_observer_that_replaced_the_replay_in_its_place_is_refused : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await LoseTheCatchUpAndRestart();
        await _observer.Replay();
        _jobs.Clear();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.ReleaseRefusedReplay();
        await SettleAgain();
    }

    [Fact] void should_replay_the_partition_again() => Replays.Single().FromSequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_hold_back_from_the_waiting_event() => Replays.Single().HeldBackFrom.ShouldEqual(_waitingEvent);
    [Fact] void should_hold_the_partition_for_the_replay() => Stored.ReplayingPartitions.ShouldContain(_waitingPartition);
}
