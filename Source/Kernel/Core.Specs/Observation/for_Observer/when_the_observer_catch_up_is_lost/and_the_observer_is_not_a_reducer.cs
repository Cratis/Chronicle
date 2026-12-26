// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_observer_is_not_a_reducer : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    [Theory]
    [InlineData(ObserverType.Projection)]
    [InlineData(ObserverType.Reactor)]
    public async Task should_catch_up_from_the_waiting_event_without_reading_a_read_model(ObserverType type)
    {
        _definitionStorage.State = _definitionStorage.State with { Type = type };
        await LoseTheCatchUpAndRestart();
        await SettleAgain();

        PartitionsCaughtUpFromTheWaitingEvent.ShouldContainOnly(_waitingPartition);
        Replays.ShouldBeEmpty();
        await _sink.DidNotReceive().GetLastHandledPosition(Arg.Any<Key>());
    }
}
