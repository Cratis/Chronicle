// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_observer_stops_again_before_it_is_settled : given.a_partition_waiting_for_the_observer_catch_up
{
    Task Establish() => DeliverLaterEventOfAnotherPartition();

    async Task Because()
    {
        await LoseTheCatchUpAndRoute();
        await RestartAndRoute();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_record_the_partition_as_failed() => _failedPartitionsStorage.State.IsFailed(_waitingPartition).ShouldBeTrue();
}
