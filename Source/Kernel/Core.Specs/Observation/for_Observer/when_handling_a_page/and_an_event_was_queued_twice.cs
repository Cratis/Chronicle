// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

public class and_an_event_was_queued_twice : given.an_observer_with_a_page_subscriber
{
    readonly Dictionary<Key, EventSequenceNumber[]> _received = [];

    void Establish() =>
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                foreach (var batch in call.Arg<IReadOnlyList<ObserverPartitionBatch>>())
                {
                    _received[batch.Partition] = [.. batch.Events.Select(_ => _.Context.SequenceNumber)];
                }

                return new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
                {
                    [(Key)"P"] = ObserverSubscriberResult.Ok(42UL),
                    [(Key)"Q"] = ObserverSubscriberResult.Ok(43UL)
                });
            });

    async Task Because() => await _observer.HandlePage(
    [
        new((Key)"P", [EventAt(42UL), EventAt(42UL)]),
        new((Key)"Q", [EventAt(43UL)])
    ]);

    [Fact] void should_deliver_the_page_in_one_call() => _pageSubscriber.Received(1).OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_deliver_the_event_once() => _received[(Key)"P"].ShouldContainOnly([(EventSequenceNumber)42UL]);
    [Fact] void should_deliver_the_other_partition() => _received[(Key)"Q"].ShouldContainOnly([(EventSequenceNumber)43UL]);
    [Fact] void should_settle_from_the_page_without_delivering_again() => _pageSubscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_move_the_cursor_past_the_whole_page() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)44UL);
    [Fact] void should_record_the_last_handled_event() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
    [Fact] void should_leave_no_partition_in_flight() => _stateStorage.State.InFlightPartitions.ShouldBeEmpty();
    [Fact] void should_not_fail_any_partition() => _failedPartitionsState.Partitions.ShouldBeEmpty();
}
