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

    [Fact] void should_leave_the_event_owned_by_one_catch_up()
    {
        var catchUp = Assert.Single(_partitionCatchUps);
        catchUp.Key.ShouldEqual((Key)Partition);
        catchUp.FromSequenceNumber.ShouldEqual((EventSequenceNumber)8UL);
    }
}
