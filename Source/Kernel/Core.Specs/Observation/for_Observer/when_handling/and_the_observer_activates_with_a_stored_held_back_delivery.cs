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
/// An observer still hands a stored held-back range to catch-up when it reactivates below the release floor.
/// </summary>
public class and_the_observer_activates_with_a_stored_held_back_delivery : given.an_observer_with_skip_detection
{
    readonly JobId _catchUpJob = JobId.New();
    bool _floorIsReached = true;

    /// <inheritdoc/>
    protected override bool HeldBackFloorIsReached => _floorIsReached;

    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL };
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(_catchUpJob));
        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(_catchUpJob, _stateStorage.State.ObserverWideClaim!.Epoch.Value, ["A", "B"], preparingSteps: true);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        _floorIsReached = false;
    }

    async Task Because()
    {
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        await _observer.CaughtUp(JobId.NotSet, 12UL, 12UL);
    }

    [Fact] void should_start_catch_up_for_the_held_back_delivery() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key.Equals((Key)"B") && _.FromSequenceNumber <= (EventSequenceNumber)10UL));
}
