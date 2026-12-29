// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class and_it_is_not_settled_yet : given.an_observer_with_a_stored_catch_up_hold
{
    static readonly Key _otherPartition = "other-partition";
    IEnumerable<Key> _leftAlone;

    async Task Establish()
    {
        await RestoreStoredHold(_grantPosition, _partition);
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(_seededPosition.Next()));
        await _observer.TransitionTo<Routing>();
    }

    async Task Because()
    {
        _leftAlone = await _observer.GetFailedPartitionKeys();
        await _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _seededPosition)]);
        await _observer.Handle(_otherPartition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _seededPosition.Next())]);
    }

    [Fact] void should_keep_observer_wide_jobs_away_from_the_partition() => _leftAlone.ShouldContainOnly(_partition);
    [Fact] void should_not_record_a_failure() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeFalse();
    [Fact] void should_not_deliver_to_the_partition() => _subscriber.DidNotReceive().OnNext(_partition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_still_deliver_to_other_partitions() => _subscriber.Received(1).OnNext(_otherPartition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_not_fail_other_partitions() => _failedPartitionsStorage.State.IsFailed(_otherPartition).ShouldBeFalse();
}
