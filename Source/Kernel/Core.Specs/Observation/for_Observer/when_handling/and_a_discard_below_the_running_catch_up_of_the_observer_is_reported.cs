// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The catch-up of the observer started at event 102 and holds the partition when the discard of event 101 is reported, so its end does not cover event 101.
/// </summary>
public class and_a_discard_below_the_running_catch_up_of_the_observer_is_reported : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        EventSequenceDoesNotHaveNextEvent(106UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 102UL, RunningState = ObserverRunningState.Active };
        await _observer.RegisterCatchingUpPartitions(["Q"]);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 101UL, 101UL)]);
    }

    async Task Because() => await _observer.CaughtUp(JobId.NotSet, 105UL, 105UL);

    [Fact] void should_still_have_a_reader_for_the_discarded_event() => (CatchUps().Any(_ => _.FromSequenceNumber <= 101UL) || _stateStorage.State.NextEventSequenceNumber <= 101UL).ShouldBeTrue();

    IEnumerable<CatchUpObserverPartitionRequest> CatchUps() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>();
}
