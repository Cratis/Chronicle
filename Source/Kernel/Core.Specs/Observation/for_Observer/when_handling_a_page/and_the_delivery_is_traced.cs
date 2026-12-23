// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling_a_page;

public class and_the_delivery_is_traced : given.a_traced_observer_with_a_page_subscriber
{
    ObserverSubscriberContext _received;

    void Establish() =>
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                _received = call.Arg<ObserverSubscriberContext>();
                return new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
                {
                    [(Key)"A"] = ObserverSubscriberResult.Ok(10UL),
                    [(Key)"B"] = ObserverSubscriberResult.Ok(11UL)
                });
            });

    Task Because() => HandlePageForTwoPartitions();

    [Fact] void should_send_the_page_delivery_as_the_parent() => _received.TraceParent.ShouldEqual(Pages.Single().Id);
    [Fact] void should_tag_the_observer_id() => Pages.Single().GetTagItem("cratis.observer.id").ShouldEqual(_observerKey.ObserverId.Value);
    [Fact] void should_tag_the_event_count_of_the_whole_page() => Pages.Single().GetTagItem("cratis.event.count").ShouldEqual(2L);
    [Fact] void should_trace_each_partition_once_beside_the_page() => Settlements.Count(_ => _.ParentSpanId == Pages.Single().ParentSpanId).ShouldEqual(2);
}
