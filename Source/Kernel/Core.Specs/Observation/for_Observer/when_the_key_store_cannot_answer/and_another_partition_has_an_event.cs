// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_key_store_cannot_answer;

public class and_another_partition_has_an_event : given.an_observer_with_subscription_for_specific_event_type
{
    async Task Establish()
    {
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(ObserverSubscriberResult.Ok(43UL));
        await _observer.PartitionFailed("held", 42UL, ["held"], string.Empty, FailureKind.ProtectedContentUnavailable);
    }

    async Task Because() => await _observer.Handle("other", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)]);

    [Fact] void should_deliver_to_the_other_partition() => _subscriber.Received(1).OnNext((Key)"other", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_keep_waiting_for_the_held_partition() => _failedPartitionsState.Partitions.Single().Partition.ShouldEqual((Key)"held");
}
