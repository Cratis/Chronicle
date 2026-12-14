// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A discard notice behind the cursor that cannot start its partition job in the same call has no durable record but the cursor:
/// it is held at the discarded event, so a restart still reads it, and no job is started (#6809).
/// </summary>
public class and_a_live_delivery_is_discarded_while_the_observer_cannot_repair : given.an_observer_with_skip_detection
{
    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Suspended };
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);

    [Fact] void should_hold_the_persisted_cursor_at_the_discarded_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)5UL);
    [Fact] void should_not_start_a_partition_catch_up() =>
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
