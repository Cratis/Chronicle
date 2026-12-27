// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_failed_delivery_reports_its_last_event.from_a_catch_up;

public class and_the_client_reports_nothing_handled : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    async Task Establish()
    {
        _events.Append(1, partition.Value.ToString()!);
        _events.Append(2, partition.Value.ToString()!);
        ClientFailsReportingNothingHandled();
        await CatchUpInOneSweep();
        ClientIsHealthy();
    }

    async Task Because()
    {
        await Retry();
        await AppendAndDeliver(3, partition);
    }

    [Fact] void should_redeliver_both_events_and_deliver_the_later_one() => _receivedByHealthyClient.ShouldContainOnly(new EventSequenceNumber(1), new EventSequenceNumber(2), new EventSequenceNumber(3));
    [Fact] void should_not_leave_the_partition_failed() => IsFailed(partition).ShouldBeFalse();
}
