// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_sink_write_fails;

public class and_it_reports_a_failure_inside_the_delivery : given.a_subscriber_whose_sink_write_fails
{
    protected override IReadOnlyCollection<FailedPartition> FailedPartitions => [new(Partition, 15UL)];

    Task Because() => Deliver(13UL, 14UL, 15UL);

    [Fact] void should_retry_from_the_first_delivered_event() => _result.FailedAt.Value.ShouldEqual(13UL);
}
