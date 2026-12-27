// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The partition failed at event 7, so its retry does not read the discarded event 5. Something else has to deliver it.
/// </summary>
public class and_a_discard_below_its_failed_partitions_retry_is_reported_while_observing : given.an_observer_with_skip_detection
{
    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 7UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);

    [Fact] void should_have_the_partition_failed() => _failedPartitionsStorage.State.IsFailed("Q").ShouldBeTrue();
    [Fact] void should_not_start_a_partition_catch_up() =>
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
    [Fact] void should_hold_the_persisted_cursor_at_the_discarded_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)5UL);
}
