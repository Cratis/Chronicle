// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_read_model_can_already_have_the_waiting_event : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    [Theory]
    [InlineData(20UL)]
    [InlineData(30UL)]
    [InlineData(null)]
    public async Task should_replay_the_partition_instead_of_catching_it_up(ulong? lastHandled)
    {
        ReadModelIsAt(lastHandled is { } position ? LastHandledPosition.At(position) : LastHandledPosition.Unknown);
        await LoseTheCatchUpAndRestart();
        await SettleAgain();

        var replay = Replays.Single();
        replay.ReplaysAllEventTypes.ShouldBeTrue();
        replay.HeldBackFrom.ShouldEqual(_waitingEvent);
        PartitionsCaughtUpFromTheWaitingEvent.ShouldNotContain(_waitingPartition);
        Stored.ReplayingPartitions.ShouldContain(_waitingPartition);
        Stored.CatchingUpPartitions.ShouldNotContain(_waitingPartition);
        Claims.Single().Holder.ShouldEqual(ClaimHolderKind.PartitionReplay);
        DoubleCountWarnings.ShouldBeEmpty();
    }
}
