// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_starting_the_catch_up_of_the_partition_keeps_throwing : given.a_partition_waiting_for_the_observer_catch_up
{
    async Task Establish()
    {
        await DeliverLaterEventOfAnotherPartition();
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(Task.FromException<Result<JobId, StartJobError>>(new IOException("The job storage is unavailable")));
    }

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        for (var pass = 0; pass < 10; pass++)
        {
            await _observer.TransitionTo<Routing>();
            await _silo.TimerRegistry.FireAllAsync();
        }
    }

    [Fact] void should_stop_after_five_attempts() => PartitionsCaughtUpFromTheWaitingEvent.Count().ShouldEqual(5);
    [Fact] void should_record_the_partition_as_failed_where_it_has_to_continue() => _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == _waitingPartition).LastAttempt.SequenceNumber.ShouldEqual(_waitingEvent);
    [Fact] void should_release_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_waitingPartition);
}
