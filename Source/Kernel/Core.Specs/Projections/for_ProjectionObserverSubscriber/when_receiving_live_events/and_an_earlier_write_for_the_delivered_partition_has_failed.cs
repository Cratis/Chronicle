// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events;

public class and_an_earlier_write_for_the_delivered_partition_has_failed : given.a_subscriber_with_an_open_bulk_window
{
    void Establish()
    {
        _queued.Add((_partition, 3UL));
        _failuresWhenDrained.Add(new SinkFailedPartition(_partition, 3UL) { Reason = "write rejected" });
    }

    async Task Because() => _result = await Deliver(ObservationOrigin.Live, 5UL);

    [Fact] void should_report_the_delivery_as_failed() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_fail_at_the_earlier_event() => _result.FailedAt.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_name_the_partition() => _result.FailedPartition.ShouldEqual(_partition);
    [Fact] void should_not_count_the_delivered_event_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_not_store_the_delivered_event() => _stored.ShouldNotContain((_partition, (EventSequenceNumber)5UL));
}
