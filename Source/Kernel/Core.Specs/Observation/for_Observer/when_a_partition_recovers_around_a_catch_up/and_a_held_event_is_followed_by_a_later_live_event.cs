// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

[PerFactSpecificationLifecycle]
public class and_a_held_event_is_followed_by_a_later_live_event : given.a_failing_partition_during_a_catch_up_walk
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_have_one_catch_up(bool walkingEveryPartition)
    {
        await DeliverAroundTheWalk(walkingEveryPartition);
        _partitionCatchUps.Count.ShouldEqual(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_catch_up_the_skipped_partition(bool walkingEveryPartition)
    {
        await DeliverAroundTheWalk(walkingEveryPartition);
        _partitionCatchUps.Select(_ => _.Key).ShouldContainOnly((Key)Partition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_catch_up_from_the_first_skipped_position(bool walkingEveryPartition)
    {
        await DeliverAroundTheWalk(walkingEveryPartition);
        _partitionCatchUps.Select(_ => _.FromSequenceNumber).ShouldContainOnly((EventSequenceNumber)8UL);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_not_deliver_either_event_live(bool walkingEveryPartition)
    {
        await DeliverAroundTheWalk(walkingEveryPartition);
        _deliveredToPartition.ShouldBeEmpty();
    }

    async Task DeliverAroundTheWalk(bool walkingEveryPartition)
    {
        await StartWalk(walkingEveryPartition);
        await RetrySucceeds();
        Append(9UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
        Append(12UL, "other");
        await ConcludeWalk();
        Append(13UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
    }
}
