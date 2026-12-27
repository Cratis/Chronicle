// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The catch-up that holds the partition reads from event 7, so its result up to event 9 says nothing about event 3.
/// </summary>
public class and_a_catch_up_of_the_partition_started_after_the_discarded_event : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        EventSequenceDoesNotHaveNextEvent(10UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 7UL, 7UL)]);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 3UL, 3UL)]);
    }

    async Task Because() => await _observer.PartitionCaughtUp("Q", 9UL, 9UL);

    [Fact] void should_catch_up_from_the_discarded_event_as_well() => CatchUps().ShouldEqual([7UL, 3UL]);

    IEnumerable<ulong> CatchUps() => _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<CatchUpObserverPartitionRequest>().Select(_ => _.FromSequenceNumber.Value);
}
