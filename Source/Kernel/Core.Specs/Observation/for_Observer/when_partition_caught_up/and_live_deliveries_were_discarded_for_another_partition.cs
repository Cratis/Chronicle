// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up;

/// <summary>
/// A live delivery for partition Q was discarded by the queue. Q is repaired on its own, so the observer-wide cursor must keep
/// moving with another partition's catch-up: holding it back would make the observer-wide read deliver other partitions twice (#6809).
/// </summary>
public class and_live_deliveries_were_discarded_for_another_partition : for_Observer.given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 102UL };
        await _observer.RegisterCatchingUpPartitions(["P"]);
        EventSequenceDoesNotHaveNextEvent(105UL);
    }

    async Task Because()
    {
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 101UL, 101UL)]);
        await _observer.PartitionCaughtUp("P", 105UL, 105UL);
    }

    [Fact] void should_not_hold_the_cursor_at_the_first_discarded_event() => _stateStorage.State.NextEventSequenceNumber.ShouldBeGreaterThan((EventSequenceNumber)101UL);
}
