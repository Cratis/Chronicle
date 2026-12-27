// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

public class and_a_live_start_gap_spilled_and_the_observer_routed_again : given.a_live_start_gap_spilled_to_catch_up
{
    EventSequenceNumber _cursorAfterRouting;

    async Task Because()
    {
        await RouteAgain();
        _cursorAfterRouting = _stateStorage.State.NextEventSequenceNumber;
        await DeliverHealthyEventLive();
        await RunCatchUpsStartedSinceTheSpill();
    }

    [Fact] void should_move_past_the_gap_when_routing() => _cursorAfterRouting.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_deliver_the_healthy_event_once() => _delivered.ShouldEqual([3UL]);
    [Fact] void should_move_past_the_healthy_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)4UL);
}
