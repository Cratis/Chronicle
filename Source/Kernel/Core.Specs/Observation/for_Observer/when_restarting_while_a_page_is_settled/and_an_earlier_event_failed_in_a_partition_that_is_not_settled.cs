// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_while_a_page_is_settled;

public class and_an_earlier_event_failed_in_a_partition_that_is_not_settled : given.a_page_that_is_settled_when_the_server_stops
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
        await DeliverAndRestart([new(partition, [first, last]), new(other_partition, [failing])], state => state.InFlightPartitions.Contains(other_partition));
    }

    [Fact] void should_deliver_the_failed_event_again() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(11));
}
