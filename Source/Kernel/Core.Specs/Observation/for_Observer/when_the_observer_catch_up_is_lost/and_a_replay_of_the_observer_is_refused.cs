// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// The refused replay handled nothing, so the partition still waits for the event the shared cursor has passed.
/// </summary>
public class and_a_replay_of_the_observer_is_refused : given.a_partition_waiting_for_the_observer_catch_up
{
    async Task Establish()
    {
        await DeliverLaterEventOfAnotherPartition();
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await _observer.Replay();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.ReleaseRefusedReplay();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_catch_up_from_the_waiting_event() => CatchUpsStartedFrom.ShouldContain(_waitingEvent);
}
