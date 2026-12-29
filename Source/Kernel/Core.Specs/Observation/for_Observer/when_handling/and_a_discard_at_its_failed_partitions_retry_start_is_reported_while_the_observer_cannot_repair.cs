// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The partition failed at the discarded event 5, so its retry starts there and the cursor does not have to remember it (#7199).
/// </summary>
public class and_a_discard_at_its_failed_partitions_retry_start_is_reported_while_the_observer_cannot_repair : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 5UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Suspended };
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);

    [Fact] void should_have_the_partition_failed() => _failedPartitionsStorage.State.IsFailed("Q").ShouldBeTrue();
    [Fact] void should_leave_the_persisted_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
}
