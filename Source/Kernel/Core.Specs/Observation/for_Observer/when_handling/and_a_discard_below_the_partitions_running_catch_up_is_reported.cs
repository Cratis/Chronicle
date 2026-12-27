// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The catch-up of the partition started at event 7 before the discard of event 5 was reported, so its end does not cover event 5.
/// </summary>
public class and_a_discard_below_the_partitions_running_catch_up_is_reported : given.an_observer_with_skip_detection
{
    CatchUpObserverPartitionRequest _running;

    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        EventSequenceDoesNotHaveNextEvent(10UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 7UL, 7UL)]);
        _running = CatchUps().Single();
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
    }

    async Task Because() => await _observer.PartitionCaughtUp("Q", 9UL, 9UL, _running.OwnershipEpoch);

    [Fact] void should_have_started_the_running_catch_up_after_the_event() => _running.FromSequenceNumber.ShouldEqual((EventSequenceNumber)7UL);
    [Fact] void should_still_have_a_reader_for_the_discarded_event() => (CatchUps().Any(_ => _.FromSequenceNumber <= 5UL) || _stateStorage.State.NextEventSequenceNumber <= 5UL).ShouldBeTrue();

    IEnumerable<CatchUpObserverPartitionRequest> CatchUps() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>();
}
