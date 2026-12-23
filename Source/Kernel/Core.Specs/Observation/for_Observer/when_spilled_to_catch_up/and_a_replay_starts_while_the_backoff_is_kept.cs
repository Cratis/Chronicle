// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_a_replay_starts_while_the_backoff_is_kept : given.an_observer_that_rejoined_the_queue_without_moving
{
    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await ConcludeWithoutMovingWhileOffTheQueue();
        await _observer.Replay();
        (await _observer.GetCurrentState()).ShouldBeOfExactType<Replay>();
        await _observer.Replayed(0UL);
        (await _observer.GetCurrentState()).ShouldBeOfExactType<Observing>();
        _jobsManager.ClearReceivedCalls();
    }

    Task Because() => ConcludeWithoutMovingWhileOffTheQueue();

    [Fact] void should_rejoin_the_physical_queue() => _queued.ShouldBeTrue();
}
