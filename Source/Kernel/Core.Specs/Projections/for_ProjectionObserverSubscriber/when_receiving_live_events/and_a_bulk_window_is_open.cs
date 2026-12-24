// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events;

public class and_a_bulk_window_is_open : given.a_subscriber_with_an_open_bulk_window
{
    (Key Partition, EventSequenceNumber SequenceNumber)[] _storedOnReturn;

    async Task Because()
    {
        _result = await Deliver(ObservationOrigin.Live, 1UL);
        _storedOnReturn = [.. _stored];
    }

    [Fact] void should_report_the_delivery_as_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_have_stored_the_write_before_returning() => _storedOnReturn.ShouldContainOnly((_partition, 1UL));
    [Fact] void should_not_leave_the_write_queued() => _queued.ShouldBeEmpty();
}
