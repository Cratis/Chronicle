// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_sink_write_fails;

public class and_it_reports_two_failures_for_the_delivered_partition : given.a_subscriber_whose_sink_write_fails
{
    protected override IReadOnlyCollection<FailedPartition> FailedPartitions => [new(Partition, 15UL), new(Partition, 10UL)];

    Task Because() => Deliver(13UL, 14UL, 15UL);

    [Fact] void should_report_the_earliest_own_failure() => _result.FailedAt.Value.ShouldEqual(10UL);
    [Fact] void should_identify_the_failed_partition() => _result.FailedPartition.ShouldEqual((Key)Partition);
    [Fact] void should_fail_the_delivery() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_report_any_events_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
