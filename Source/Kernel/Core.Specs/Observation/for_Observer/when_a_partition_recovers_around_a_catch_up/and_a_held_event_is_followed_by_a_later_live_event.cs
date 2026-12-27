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
    public async Task should_leave_both_events_in_order_for_the_partition_catch_up(bool walkingEveryPartition)
    {
        await StartWalk(walkingEveryPartition);
        await RetrySucceeds();
        Append(9UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);
        Append(12UL, "other");
        await ConcludeWalk();
        Append(13UL, Partition);
        await _observer.Handle((Key)Partition, [_log[^1]]);

        var catchUp = Assert.Single(_partitionCatchUps);
        catchUp.Key.ShouldEqual((Key)Partition);
        catchUp.FromSequenceNumber.ShouldEqual((EventSequenceNumber)8UL);
        _deliveredToPartition.ShouldBeEmpty();
    }
}
