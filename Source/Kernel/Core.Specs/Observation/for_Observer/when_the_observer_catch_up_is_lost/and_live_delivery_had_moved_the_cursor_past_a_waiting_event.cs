// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_live_delivery_had_moved_the_cursor_past_a_waiting_event : given.a_partition_waiting_for_the_observer_catch_up
{
    Task Establish() => DeliverLaterEventOfAnotherPartition();

    Task Because() => LoseTheCatchUpAndRestart();

    [Fact] void should_catch_up_from_the_waiting_event() => CatchUpsStartedFrom.ShouldContain(_waitingEvent);
}
