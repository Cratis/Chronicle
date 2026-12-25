// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_starting_the_catch_up_of_the_partition_fails : given.a_partition_waiting_for_the_observer_catch_up
{
    int _attempts;

    async Task Establish()
    {
        await DeliverLaterEventOfAnotherPartition();
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(_ => ++_attempts == 1
                ? throw new IOException("The job storage is unavailable")
                : Result<JobId, StartJobError>.Success(JobId.New()));
    }

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        await _observer.TransitionTo<Routing>();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_try_again_from_the_waiting_event() => PartitionsCaughtUpFromTheWaitingEvent.Count().ShouldEqual(2);
    [Fact] void should_not_fail_the_partition() => _failedPartitionsStorage.State.IsFailed(_waitingPartition).ShouldBeFalse();
}
