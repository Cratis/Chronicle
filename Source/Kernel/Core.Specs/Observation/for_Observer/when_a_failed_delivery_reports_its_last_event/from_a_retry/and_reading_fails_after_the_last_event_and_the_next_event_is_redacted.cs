// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_failed_delivery_reports_its_last_event.from_a_retry;

public class and_reading_fails_after_the_last_event_and_the_next_event_is_redacted : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        await Retry(failureAfterReading: () => new InvalidOperationException("read failed"));
        _events.Append(43, partition.Value.ToString()!);
        _events.Redact(43);
    }

    Task Because() => Retry();

    [Fact] void should_have_retried_from_the_redacted_event() => _retryStarts[^1].ShouldEqual(new EventSequenceNumber(43));
    [Fact] void should_move_past_the_redacted_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(44));
    [Fact] void should_not_deliver_the_redacted_event() => _receivedByHealthyClient.ShouldNotContain(new EventSequenceNumber(43));
    [Fact] void should_not_leave_the_partition_failed() => IsFailed(partition).ShouldBeFalse();
}
