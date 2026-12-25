// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_failed_delivery_reports_its_last_event.from_a_retry;

public class and_a_later_event_is_in_another_partition : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        _events.Append(43, partition.Value.ToString()!);
        await PartitionHasFailedAt(42);
        ClientFailsAfterReportingTheLastEvent();
        await Retry();
        ClientIsHealthy();
    }

    async Task Because()
    {
        await Retry();
        await AppendAndDeliver(44, other_partition);
    }

    [Fact] void should_redeliver_the_failed_event_to_the_healthy_client() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(43));
    [Fact] void should_deliver_the_later_event() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(44));
    [Fact] void should_have_given_the_failed_event_to_the_broken_client() => _receivedByBrokenClient.ShouldContain(new EventSequenceNumber(43));
    [Fact] void should_not_leave_the_partition_failed() => IsFailed(partition).ShouldBeFalse();
}
