// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_two_discards_of_one_partition_wait_for_a_repair : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Suspended };
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 4UL, 5UL)]);
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 3UL, 3UL)]);

    [Fact] void should_store_one_range_for_both() => _stateStorage.State.HeldBackDeliveries!.ShouldEqual([new HeldBackPartition("Q", 3UL, 5UL)]);
}
