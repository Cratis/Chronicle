// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// Chronicle #4583: partition B is held back on event 10 while it catches up, then the grain is lost before partition A's step hands over.
/// B is still catching up, so live delivery holds the event back. The observer-wide position then moves to 13, and B:10
/// must still be handed to a catch-up of its own instead of being skipped.
/// </summary>
public class and_the_observer_reactivates_between_a_held_back_event_and_the_handover : given.an_observer_with_skip_detection
{
    readonly JobId _catchUpJob = JobId.New();
    Cratis.Chronicle.Storage.Observation.HeldBackPartition[] _persistedBeforeCrash;
    Cratis.Chronicle.Storage.Observation.HeldBackPartition[] _seededAfterCrash;

    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL };
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(_catchUpJob));
        await _observer.CatchUp();
    }

    async Task Because()
    {
        await _observer.RegisterCatchingUpPartitions(_catchUpJob, _stateStorage.State.ObserverWideClaim!.Epoch.Value, ["A", "B"], preparingSteps: true);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        _persistedBeforeCrash = _stateStorage.State.HeldBackDeliveries?.ToArray();
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        _seededAfterCrash = _stateStorage.State.HeldBackDeliveries?.ToArray();
        await _observer.CaughtUp(JobId.NotSet, 12UL, 12UL);
    }

    [Fact] void should_start_a_catch_up_for_the_partition_that_missed_the_event() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key.Equals((Key)"B") && _.FromSequenceNumber <= (EventSequenceNumber)10UL));
    [Fact] void should_have_persisted_before_crash() => (_persistedBeforeCrash?.Length ?? -1).ShouldEqual(1);
    [Fact] void should_have_after_crash() => (_seededAfterCrash?.Length ?? -1).ShouldEqual(1);
    [Fact] void should_not_deliver_the_event_live() =>
        _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
}
