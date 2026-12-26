// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// The hold and the claim move from the catch-up to the replay in one write, so whichever state a crash leaves behind has one owner.
/// </summary>
public class and_the_observer_stops_while_a_replay_takes_its_place : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_have_one_owner_in_the_stored_state_and_after_the_restart(bool afterTheWrite)
    {
        ObserverState beforeWrite = null!;
        ObserverState afterWrite = null!;
        _sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(_ =>
        {
            beforeWrite ??= Copy();
            return Task.FromResult(LastHandledPosition.At(_waitingEvent));
        });
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>()).Returns(call =>
        {
            afterWrite = Copy();
            return Result<JobId, StartJobError>.Success(StoreJob(call.Arg<ReplayObserverPartitionRequest>()));
        });
        await LoseTheCatchUpAndRestart();

        if (!afterTheWrite) _jobs.Clear();
        _stateStorage.State = afterTheWrite ? afterWrite : beforeWrite;
        ShouldBeHeldOnceBy(afterTheWrite ? ClaimHolderKind.PartitionReplay : ClaimHolderKind.PartitionCatchUp);
        await RestartAndRoute();
        await SettleAgain();

        // Only the activation knew where the catch-up had to continue, so before the write the partition is failed for a replay.
        if (!afterTheWrite)
        {
            Failed.Single().IsQuarantined.ShouldBeTrue();
            Stored.CatchingUpPartitions.ShouldNotContain(_waitingPartition);
            Stored.ReplayingPartitions.ShouldNotContain(_waitingPartition);
            return;
        }

        Failed.ShouldBeEmpty();
        ShouldBeHeldOnceBy(ClaimHolderKind.PartitionReplay);
        Claims.Single().Epoch.Value.ShouldEqual(Replays.Single().OwnershipEpoch!.Value);
    }

    void ShouldBeHeldOnceBy(ClaimHolderKind holder)
    {
        Claims.Single().Holder.ShouldEqual(holder);
        Stored.ReplayingPartitions.Contains(_waitingPartition).ShouldEqual(holder == ClaimHolderKind.PartitionReplay);
        Stored.CatchingUpPartitions.Contains(_waitingPartition).ShouldEqual(holder == ClaimHolderKind.PartitionCatchUp);
    }

    ObserverState Copy() => Stored with
    {
        ReplayingPartitions = Stored.ReplayingPartitions.ToHashSet(),
        CatchingUpPartitions = Stored.CatchingUpPartitions.ToHashSet()
    };
}
