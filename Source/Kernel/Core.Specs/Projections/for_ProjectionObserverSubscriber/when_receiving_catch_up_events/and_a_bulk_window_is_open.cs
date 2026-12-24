// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_catch_up_events;

public class and_a_bulk_window_is_open : when_receiving_live_events.given.a_subscriber_with_an_open_bulk_window
{
    async Task Because() => _result = await Deliver(ObservationOrigin.CatchUp, 1UL);

    [Fact] void should_report_the_delivery_as_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_leave_the_write_in_the_window() => _queued.ShouldContainOnly((_partition, 1UL));
    [Fact] void should_not_write_immediately() => _sink.DidNotReceiveWithAnyArgs().ApplyChangesImmediatelyWithResult(default!, default!, default!, default);
}
