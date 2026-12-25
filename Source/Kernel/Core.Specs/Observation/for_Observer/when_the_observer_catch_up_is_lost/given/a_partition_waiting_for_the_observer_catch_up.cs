// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost.given;

public class a_partition_waiting_for_the_observer_catch_up : for_Observer.given.an_observer_with_subscription_for_specific_event_type
{
    protected static readonly EventSequenceNumber _waitingEvent = 20UL;
    protected static readonly EventSequenceNumber _laterEvent = 100UL;
    protected static readonly Key _waitingPartition = "waiting-partition";
    static readonly Key _otherPartition = "other-partition";
    protected readonly JobId _catchUpJob = JobId.New();
    protected IEnumerable<Key> _leftOutOfAnotherCatchUp = [];

    protected IEnumerable<EventSequenceNumber> CatchUpsStartedFrom => _jobsManager.ReceivedCalls()
        .SelectMany(_ => _.GetArguments())
        .Select(_ => _ switch
        {
            CatchUpObserverRequest request => request.FromEventSequenceNumber,
            CatchUpObserverPartitionRequest request when request.Key == _waitingPartition => request.FromSequenceNumber,
            _ => EventSequenceNumber.Unavailable
        })
        .Where(_ => _.IsActualValue);

    protected IEnumerable<Key> PartitionsCaughtUpFromTheWaitingEvent => _jobsManager.ReceivedCalls()
        .SelectMany(_ => _.GetArguments())
        .OfType<CatchUpObserverPartitionRequest>()
        .Where(_ => _.FromSequenceNumber == _waitingEvent)
        .Select(_ => _.Key);

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 19UL, NextEventSequenceNumber = _waitingEvent };
        _eventSequence.GetTailSequenceNumber().Returns(_laterEvent);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(call => NextAfter(call.Arg<EventSequenceNumber>(), _waitingEvent, _laterEvent));
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_waitingPartition)
            .Returns(call => NextAfter(call.Arg<EventSequenceNumber>(), _waitingEvent));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(_catchUpJob));
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(_ => Result<JobId, StartJobError>.Success(JobId.New()));
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => ObserverSubscriberResult.Ok(call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber));

        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(_catchUpJob, _stateStorage.State.ObserverWideClaim!.Epoch.Value, [_waitingPartition], preparingSteps: true);
    }

    protected Task HoldForTheSameCatchUp(IEnumerable<Key> partitions)
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(call => NextAfter(call.Arg<EventSequenceNumber>(), _waitingEvent));
        return _observer.RegisterCatchingUpPartitions(_catchUpJob, _stateStorage.State.ObserverWideClaim!.Epoch.Value, partitions, preparingSteps: true);
    }

    protected Task DeliverLaterEventOfAnotherPartition() =>
        _observer.Handle(_otherPartition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _laterEvent)]);

    protected async Task LoseTheCatchUpAndRestart()
    {
        await LoseTheCatchUpAndRoute();
        await _silo.TimerRegistry.FireAllAsync();
    }

    protected async Task LoseTheCatchUpAndRoute()
    {
        _jobStorage.GetJob(_catchUpJob).Returns(Catch<JobState, JobError>.FromError(JobError.NotFound));
        _jobsManager.ClearReceivedCalls();
        await RestartAndRoute();
    }

    protected async Task RestartAndRoute()
    {
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
    }

    protected async Task ConcludeAnotherCatchUp()
    {
        var another = JobId.New();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(another));
        await _observer.CatchUp();
        _leftOutOfAnotherCatchUp = [.. await _observer.GetFailedPartitionKeys()];
        await _observer.RegisterCatchingUpPartitions(another, _stateStorage.State.ObserverWideClaim!.Epoch.Value, []);
        await _observer.CaughtUp(another, 150UL);
    }

    protected void HandleTheWaitingEventBeforeTheLoss() =>
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_waitingPartition)
            .Returns(EventSequenceNumber.Unavailable);

    static EventSequenceNumber NextAfter(EventSequenceNumber from, params EventSequenceNumber[] events) =>
        Array.Find(events, _ => _ >= from) ?? EventSequenceNumber.Unavailable;
}
