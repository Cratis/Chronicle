// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_failed_delivery_reports_its_last_event.from_a_retry;

public class and_reading_times_out_after_the_last_event_and_a_later_event_is_appended : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    bool _failedAfterTheFirstRetry;

    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        await Retry(failureAfterReading: () => new TimeoutException("read timed out"), attempts: TransientTimeouts.MaximumAttempts);
        _failedAfterTheFirstRetry = IsFailed(partition);
    }

    async Task Because()
    {
        await Retry();
        await AppendAndDeliver(43, partition);
    }

    [Fact] void should_deliver_the_later_event() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(43));
    [Fact] void should_have_delivered_the_event_before_the_read_failed() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(42));
    [Fact] void should_have_kept_the_partition_failed_after_the_first_retry() => _failedAfterTheFirstRetry.ShouldBeTrue();
    [Fact] void should_not_leave_the_partition_failed() => IsFailed(partition).ShouldBeFalse();
}
