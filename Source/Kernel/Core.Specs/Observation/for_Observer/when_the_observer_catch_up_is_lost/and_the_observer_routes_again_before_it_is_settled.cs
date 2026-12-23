// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_observer_routes_again_before_it_is_settled : given.a_partition_waiting_for_the_observer_catch_up
{
    Task Establish() => DeliverLaterEventOfAnotherPartition();

    async Task Because()
    {
        await LoseTheCatchUpAndRoute();
        await _observer.TransitionTo<Routing>();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_catch_up_from_the_waiting_event() => CatchUpsStartedFrom.ShouldContain(_waitingEvent);
    [Fact] void should_not_fail_the_partition() => _failedPartitionsStorage.State.IsFailed(_waitingPartition).ShouldBeFalse();
}
