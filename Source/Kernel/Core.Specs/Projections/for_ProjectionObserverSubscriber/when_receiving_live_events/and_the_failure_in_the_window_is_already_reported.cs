// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events;

public class and_the_failure_in_the_window_is_already_reported : given.a_subscriber_with_an_open_bulk_window
{
    ObserverSubscriberResult _first;
    ObserverSubscriberResult _second;

    async Task Establish()
    {
        _sink.FlushBulk().Returns(Task.FromException<BulkFlushResult>(new BulkWindowHasFailedWrites()));
        _first = await Deliver(ObservationOrigin.Live, 1UL);
    }

    async Task Because() => _second = await Deliver(ObservationOrigin.Live, 2UL);

    [Fact] void should_report_the_first_delivery_as_handled() => _first.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_report_the_second_delivery_as_handled() => _second.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_store_both_writes() => _stored.ShouldContainOnly((_partition, 1UL), (_partition, 2UL));
    [Fact] async Task should_not_report_a_failed_partition() => await _observer.DidNotReceiveWithAnyArgs().PartitionFailed(default!, default!, default!, default!, default);
}
