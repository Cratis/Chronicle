// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_while_a_page_is_settled;

public class and_no_partition_is_settled_yet : given.a_page_that_is_being_settled
{
    bool _delivered;

    void Establish() => _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
        .Returns(_ =>
        {
            _delivered = true;
            return new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [partition] = ObserverSubscriberResult.Ok(12UL),
                [other_partition] = ObserverSubscriberResult.Ok(11UL)
            });
        });

    async Task Because()
    {
        var first = Append(10, partition);
        var second = Append(11, other_partition);
        var third = Append(12, partition);
        await DeliverAndRestart([new(partition, [first, third]), new(other_partition, [second])], _ => !_delivered);
    }

    [Fact] void should_have_delivered_the_page_before_the_restart() => _delivered.ShouldBeTrue();
    [Fact] void should_deliver_every_event_of_the_page_again() => _receivedByHealthyClient.Distinct().ShouldContainOnly([new EventSequenceNumber(10), new EventSequenceNumber(11), new EventSequenceNumber(12)]);
}
