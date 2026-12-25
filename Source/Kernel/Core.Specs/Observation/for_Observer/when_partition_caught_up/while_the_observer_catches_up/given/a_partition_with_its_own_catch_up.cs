// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up.given;

/// <summary>
/// A partition catches up on its own from event 20. An observer-wide catch-up that leaves it out starts meanwhile.
/// </summary>
public class a_partition_with_its_own_catch_up : when_the_observer_catch_up_is_lost.given.a_partition_waiting_for_the_observer_catch_up
{
    protected static readonly EventSequenceNumber _nextEvent = 101UL;
    protected static readonly EventSequenceNumber _concludedAt = 150UL;
    protected JobId _observerCatchUp = JobId.New();
    protected EventSequenceNumber[] _eventsOfThePartition = [_waitingEvent];

    protected bool IsHeld => _stateStorage.State.CatchingUpPartitions.Contains(_waitingPartition);
    protected IEnumerable<EventSequenceNumber> PartitionCaughtUpFrom => _jobsManager.ReceivedCalls()
        .SelectMany(_ => _.GetArguments())
        .OfType<CatchUpObserverPartitionRequest>()
        .Where(_ => _.Key == _waitingPartition)
        .Select(_ => _.FromSequenceNumber);

    async Task Establish()
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_waitingPartition)
            .Returns(call => Array.Find(_eventsOfThePartition, _ => _ >= call.Arg<EventSequenceNumber>()) ?? EventSequenceNumber.Unavailable);
        await DeliverLaterEventOfAnotherPartition();
        await LoseTheCatchUpAndRestart();
    }

    protected async Task StartObserverCatchUp(bool walkingEveryPartition = false)
    {
        _observerCatchUp = JobId.New();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(_ => Result<JobId, StartJobError>.Success(_observerCatchUp));
        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(_observerCatchUp, _stateStorage.State.ObserverWideClaim!.Epoch.Value, [], walkingEveryPartition);
        _jobsManager.ClearReceivedCalls();
    }

    protected Task ReportThePartition() => _observer.PartitionCaughtUp(_waitingPartition, _waitingEvent, _waitingEvent);

    protected Task ConcludeObserverCatchUp() => _observer.CaughtUp(_observerCatchUp, _concludedAt, _concludedAt);
}
