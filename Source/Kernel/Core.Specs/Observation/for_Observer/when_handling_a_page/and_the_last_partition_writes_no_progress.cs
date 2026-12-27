// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

public class and_the_last_partition_writes_no_progress : given.a_page_that_is_being_settled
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
        await _observer.HandlePage([new(partition, [first, last]), new(other_partition, [failing])]);
    }

    [Fact] void should_store_the_position_reached_by_the_page() => _writes.PersistedState.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)13UL);

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, StatePersistenceBatchInterval = 1 };
}
