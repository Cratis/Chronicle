// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_failed_delivery_reports_its_last_event.from_a_retry;

public class and_reading_fails_after_the_last_event_and_an_event_is_appended_before_the_retry : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        await Retry(failureAfterReading: () => new InvalidOperationException("read failed"));
        _events.Append(43, partition.Value.ToString()!);
    }

    async Task Because()
    {
        await Retry();

        // Live delivery offering the same event after the retry has handled it.
        await _observer.Handle(partition, [_events.At(43)]);
    }

    [Fact] void should_deliver_the_event_exactly_once() => _receivedByHealthyClient.Count(_ => _ == new EventSequenceNumber(43)).ShouldEqual(1);
    [Fact] void should_not_leave_the_partition_failed() => IsFailed(partition).ShouldBeFalse();
}
