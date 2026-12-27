// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

[PerFactSpecificationLifecycle]
public class and_the_next_event_was_not_part_of_the_walk : given.a_failing_partition_during_a_catch_up_walk
{
    [Fact]
    public async Task should_not_start_a_partition_catch_up_if_nothing_was_skipped()
    {
        await StartWalk();
        await RetrySucceeds();
        Append(12UL, "other");

        await ConcludeWalk();

        _partitionCatchUps.ShouldBeEmpty();
        _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_deliver_or_own_the_later_event(bool arrivesWhileWalking)
    {
        await StartWalk();
        await RetrySucceeds();
        Append(12UL, "other");
        if (arrivesWhileWalking) await DeliverLaterEvent();

        await ConcludeWalk();
        if (arrivesWhileWalking)
        {
            // Let the scheduled live handoff read the tail without requiring another live arrival.
            await _silo.TimerRegistry.FireAllAsync();
        }
        else
        {
            await DeliverLaterEvent();
        }

        IsHandledOrOwned(14UL).ShouldBeTrue();
        _partitionCatchUps.Exists(_ => _.FromSequenceNumber < 14UL).ShouldBeFalse();
        _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    }

    async Task DeliverLaterEvent()
    {
        Append(14UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
    }
}
