// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_repair_needs_an_already_retried_event : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    async Task Establish()
    {
        _events.Append(44, partition.Value.ToString()!);
        await Retry();
        await _observer.Handle(other_partition, [_events.At(_undelivered)]);
        await CompleteStartedPartitionCatchUps();
        await AppendAndDeliver(45, other_partition);
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.LiveDeliveriesDiscarded([new(partition, 44UL, 44UL)]);
        await RunStartedCatchUps();
    }

    /// <summary>
    /// A catch-up of the other partition that is still open keeps the cursor below the discarded event, and the observer then leaves
    /// the event to the observer-wide catch-up instead of repairing it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task CompleteStartedPartitionCatchUps()
    {
        await RunStartedCatchUps();
        foreach (var request in StartedRequests<CatchUpObserverPartitionRequest>())
        {
            await _observer.PartitionCaughtUp(request.Key, _undelivered, _undelivered, request.OwnershipEpoch);
        }
    }

    [Fact] void should_redeliver_the_event_in_the_repair() => _receivedByHealthyClient.Count(_ => _ == 44UL).ShouldEqual(2);
}
