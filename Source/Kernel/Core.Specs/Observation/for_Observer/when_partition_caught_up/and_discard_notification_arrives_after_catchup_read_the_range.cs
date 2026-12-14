// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up;

/// <summary>
/// The spill's own catch-up already read and delivered the discarded range of partition P before the queue's unawaited
/// notification arrived. Rewinding the cursor then would deliver those events a second time.
/// </summary>
public class and_discard_notification_arrives_after_catchup_read_the_range : for_Observer.given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 106UL };
        await _observer.RegisterCatchingUpPartitions(["P"]);
        EventSequenceDoesNotHaveNextEvent(105UL);
    }

    async Task Because()
    {
        await _observer.PartitionCaughtUp("P", 105UL, 105UL);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("P", 101UL, 105UL)]);
    }

    [Fact] void should_not_rewind_the_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)106UL);
}
