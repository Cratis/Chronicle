// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_failed_delivery_reports_its_last_event.from_a_retry;

/// <summary>
/// Live delivery skips the event because the partition is still failed, and the retry has already looked for it.
/// </summary>
public class and_the_event_at_its_start_is_stored_after_the_last_lookup : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    bool _failedWhenOfferedLive;

    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        await PartitionHasFailedAt(43);
    }

    async Task Because()
    {
        await Retry(afterLastLookup: async () =>
        {
            _failedWhenOfferedLive = IsFailed(partition);
            await _observer.Handle(partition, [_events.Append(43, partition.Value.ToString()!)]);
        });
        await RunStartedCatchUps();
    }

    [Fact] void should_have_offered_the_event_before_the_failure_was_cleared() => _failedWhenOfferedLive.ShouldBeTrue();
    [Fact] void should_deliver_the_event_exactly_once() => _receivedByHealthyClient.ShouldContainOnly([new EventSequenceNumber(43)]);
    [Fact] void should_not_leave_the_partition_failed() => IsFailed(partition).ShouldBeFalse();
}
