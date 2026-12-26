// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_read_model_does_not_have_the_waiting_event : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    [Theory]
    [InlineData(19UL)]
    [InlineData(null)]
    public async Task should_catch_up_from_the_waiting_event(ulong? lastHandled)
    {
        ReadModelIsAt(lastHandled is { } position ? LastHandledPosition.At(position) : LastHandledPosition.NoRow);
        await LoseTheCatchUpAndRestart();
        await SettleAgain();

        PartitionsCaughtUpFromTheWaitingEvent.ShouldContainOnly(_waitingPartition);
        Replays.ShouldBeEmpty();
        DoubleCountWarnings.ShouldBeEmpty();
    }
}
