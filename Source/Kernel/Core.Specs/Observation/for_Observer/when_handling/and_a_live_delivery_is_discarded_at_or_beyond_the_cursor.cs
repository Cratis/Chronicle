// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A discarded live delivery at or beyond the cursor is read by the observer-wide catch-up that follows the spill. A partition
/// catch-up as well, or a rewind of the cursor, would deliver other partitions' events twice (#6809).
/// </summary>
public class and_a_live_delivery_is_discarded_at_or_beyond_the_cursor : given.an_observer_with_skip_detection
{
    void Establish() => _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL };

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 12UL, 14UL)]);

    [Fact] void should_not_start_a_partition_catch_up() =>
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
    [Fact] void should_not_move_the_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
}
