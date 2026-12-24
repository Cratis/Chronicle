// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events;

public class and_an_earlier_write_in_the_window_has_failed : given.a_subscriber_with_an_open_bulk_window
{
    static readonly Key _otherPartition = (Key)"the-other-partition";

    void Establish()
    {
        _queued.Add((_otherPartition, 7UL));
        _failuresWhenDrained.Add(new SinkFailedPartition(_otherPartition, 7UL) { Reason = "write rejected" });
    }

    async Task Because() => _result = await Deliver(ObservationOrigin.Live, 10UL);

    [Fact] void should_report_the_delivery_as_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_store_its_own_write() => _stored.ShouldContain((_partition, 10UL));
    [Fact] async Task should_report_the_other_partition_from_its_failed_event() => await _observer.Received(1).PartitionFailed(_otherPartition, 7UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);
}
