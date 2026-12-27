// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

public class and_a_write_fails_before_a_failed_partition_is_settled : given.a_page_that_is_being_settled
{
    void Establish() => _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
        .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
        {
            [partition] = ObserverSubscriberResult.Ok(12UL),
            [other_partition] = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The event could not be handled")
        }));

    async Task Because()
    {
        var first = Append(10, partition);
        var failing = Append(11, other_partition);
        var last = Append(12, partition);

        // The first partition is stored as settled, and the next write is the one before the other partition is settled.
        await DeliverWithFailingWriteAndCatchUp(
            [new(partition, [first, last]), new(other_partition, [failing])],
            _ => IsOnlyTheOtherPartitionInFlight(_writes.PersistedState.InFlightPartitions));
    }

    [Fact] void should_have_failed_the_page() => _pageFailure.ShouldNotBeNull();
    [Fact] void should_deliver_the_failed_event_again() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(11));

    static bool IsOnlyTheOtherPartitionInFlight(IEnumerable<Key> inFlight) => inFlight.Contains(other_partition) && !inFlight.Contains(partition);
}
