// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_replay_in_its_place_is_refused : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_catch_up_from_the_waiting_event_without_another_replay(bool whenItStarts)
    {
        if (whenItStarts) ReplayIsNotAdmitted();
        await LoseTheCatchUpAndRestart();
        var replay = Replays.Single();
        if (!whenItStarts)
        {
            _jobs.Clear();
            await _observer.ReleaseRefusedPartitionReplay(_waitingPartition, replay.HeldBackFrom, replay.OwnershipEpoch);
        }

        Stored.ReplayingPartitions.ShouldNotContain(_waitingPartition);
        Stored.CatchingUpPartitions.ShouldContain(_waitingPartition);
        var claim = Claims.Single();
        claim.Holder.ShouldEqual(ClaimHolderKind.PartitionCatchUp);
        claim.Epoch.Value.ShouldBeGreaterThan(replay.OwnershipEpoch!.Value);
        claim.ResumePosition.ShouldEqual(_waitingEvent);

        await SettleAgain();

        PartitionsCaughtUpFromTheWaitingEvent.ShouldContainOnly(_waitingPartition);
        Replays.Count().ShouldEqual(1);
        DoubleCountWarnings.Count().ShouldEqual(1);
    }
}
