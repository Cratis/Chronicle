// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_while_a_page_is_settled;

public class and_a_partition_left_over_after_cutting_is_not_delivered_yet : given.a_page_that_is_settled_when_the_server_stops
{
    static readonly Key _leftOver = "left-over-partition";
    bool _leftOverDelivered;

    void Establish()
    {
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => new ObserverPageResult(call.Arg<IReadOnlyList<ObserverPartitionBatch>>()
                .ToDictionary(_ => _.Partition, _ => ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber))));
        _pageSubscriber.OnNext(_leftOver, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_ =>
            {
                _leftOverDelivered = true;
                return ObserverSubscriberResult.Ok(12UL);
            });
    }

    async Task Because()
    {
        AppendedEvent[] events = [Append(10, partition), Append(11, other_partition), Append(12, _leftOver), Append(13, partition), Append(14, other_partition)];
        await DeliverAndRestart(
            [new(partition, [events[0], events[3]]), new(other_partition, [events[1], events[4]]), new(_leftOver, [events[2]])],
            state => !_leftOverDelivered && !state.InFlightPartitions.Contains(_leftOver));
    }

    [Fact] void should_have_reached_the_partition_before_the_restart() => _leftOverDelivered.ShouldBeTrue();
    [Fact] void should_deliver_the_event_that_was_left_over() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(12));

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, LiveDeliveryBudget = 4 };
}
