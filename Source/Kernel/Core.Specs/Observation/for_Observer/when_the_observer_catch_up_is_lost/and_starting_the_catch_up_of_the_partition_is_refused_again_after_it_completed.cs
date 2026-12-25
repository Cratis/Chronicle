// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// Only starts that follow each other without a completed catch-up count towards giving up.
/// </summary>
public class and_starting_the_catch_up_of_the_partition_is_refused_again_after_it_completed : given.a_partition_waiting_for_the_observer_catch_up
{
    const int RefusalsBeforeGivingUp = 4;

    async Task Establish()
    {
        await DeliverLaterEventOfAnotherPartition();
        RefuseToStart();
        await LoseTheCatchUpAndRestart();
        await RouteAndSettle(RefusalsBeforeGivingUp - 1);

        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(_ => Result<JobId, StartJobError>.Success(JobId.New()));
        await RouteAndSettle(1);
        HandleTheWaitingEventBeforeTheLoss();
        await _observer.PartitionCaughtUp(_waitingPartition, _waitingEvent, _waitingEvent);
        await _observer.TransitionTo<Routing>();
        await LoseAnotherCatchUpWithoutRestart();
        _jobsManager.ClearReceivedCalls();
        RefuseToStart();
    }

    Task Because() => RouteAndSettle(RefusalsBeforeGivingUp);

    [Fact] void should_try_as_many_times_as_before() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments())
        .OfType<CatchUpObserverPartitionRequest>().Count(_ => _.Key == _waitingPartition).ShouldEqual(RefusalsBeforeGivingUp);
    [Fact] void should_not_record_the_partition_as_failed() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    [Fact] void should_keep_the_hold() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_waitingPartition);

    void RefuseToStart() =>
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(_ => Result<JobId, StartJobError>.Failed(StartJobError.Unknown));

    async Task RouteAndSettle(int times)
    {
        for (var time = 0; time < times; time++)
        {
            await _observer.TransitionTo<Routing>();
            await _silo.TimerRegistry.FireAllAsync();
        }
    }

    async Task LoseAnotherCatchUpWithoutRestart()
    {
        var another = JobId.New();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(another));
        _jobStorage.GetJob(another).Returns(Catch<JobState, JobError>.FromError(JobError.NotFound));
        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(another, _stateStorage.State.ObserverWideClaim!.Epoch.Value, [_waitingPartition], preparingSteps: true);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_waitingPartition)
            .Returns(call => call.Arg<EventSequenceNumber>());
    }
}
