// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_with_a_discarded_delivery.given;

/// <summary>
/// The position of the observer is at 10, so nothing but a repair of its own reads an earlier event whose live delivery was discarded.
/// </summary>
public class an_observer_that_passed_the_discarded_delivery : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_skip_detection
{
    protected IEnumerable<CatchUpObserverPartitionRequest> _catchUps =>
        _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>();

    protected IEnumerable<HeldBackPartition> _stored => _stateStorage.State.HeldBackDeliveries ?? [];

    void Establish()
    {
        PersistStartedPartitionCatchUps();
        EventSequenceDoesNotHaveNextEvent(10UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
    }

    protected Task Discard(EventSequenceNumber sequenceNumber) =>
        _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", sequenceNumber, sequenceNumber)]);

    /// <summary>
    /// Ends the activation without a flush, and forgets the jobs that were started before that.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task Restart()
    {
        await Crash();
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
    }
}
