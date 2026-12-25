// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_failed_delivery_reports_its_last_event.from_a_retry;

public class and_the_client_reports_nothing_handled : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        _events.Append(43, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        ClientFailsReportingNothingHandled();
        await Retry();
        ClientIsHealthy();
    }

    async Task Because()
    {
        await Retry();
        await AppendAndDeliver(44, partition);
    }

    [Fact] void should_redeliver_both_events_and_deliver_the_later_one() => _receivedByHealthyClient.ShouldContainOnly(new EventSequenceNumber(42), new EventSequenceNumber(43), new EventSequenceNumber(44));
    [Fact] void should_not_leave_the_partition_failed() => IsFailed(partition).ShouldBeFalse();
}
