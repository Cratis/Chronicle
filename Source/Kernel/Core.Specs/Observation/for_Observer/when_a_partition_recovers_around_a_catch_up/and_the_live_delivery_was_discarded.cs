// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_live_delivery_was_discarded : given.a_failing_partition_during_a_catch_up_walk
{
    async Task Establish()
    {
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        await ConcludeWalk();
    }

    Task Because() => _observer.LiveDeliveriesDiscarded([new((Key)Partition, 9UL, 9UL)]);

    [Fact] void should_have_one_catch_up() => _partitionCatchUps.Count.ShouldEqual(1);
    [Fact] void should_catch_up_the_skipped_partition() => _partitionCatchUps.Select(_ => _.Key).ShouldContainOnly((Key)Partition);
    [Fact] void should_catch_up_from_the_first_skipped_position() => _partitionCatchUps.Select(_ => _.FromSequenceNumber).ShouldContainOnly((EventSequenceNumber)8UL);
}
