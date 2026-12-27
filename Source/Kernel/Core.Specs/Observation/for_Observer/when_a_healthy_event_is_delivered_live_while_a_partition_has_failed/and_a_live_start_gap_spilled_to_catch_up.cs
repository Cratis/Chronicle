// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

public class and_a_live_start_gap_spilled_to_catch_up : given.a_live_start_gap_spilled_to_catch_up
{
    async Task Because()
    {
        await DeliverHealthyEventLive();
        await RouteAgain();
        await RunCatchUpsStartedSinceTheSpill();
    }

    [Fact] void should_start_a_catch_up_for_the_spill() => _startedBySpill.ShouldEqual(1);
    [Fact] void should_stay_at_the_gap_until_it_routes_again() => _cursorAfterSpill.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_deliver_the_healthy_event_once() => _delivered.ShouldEqual([3UL]);
    [Fact] void should_move_past_the_healthy_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)4UL);
}
