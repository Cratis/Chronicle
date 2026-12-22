// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_history_is_withheld : given.a_client_without_page_delivery
{
    void Establish()
    {
        _eventCompliance
            .ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(call => Task.FromResult(call.Arg<IEnumerable<AppendedEvent>>().Select(_ => _ with { HistoryWithheld = true }).ToArray()));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(1));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_hand_the_client_the_events_released_for_delivery() =>
        _client.Received(1).OnNext(Arg.Any<Key>(), Arg.Is<IEnumerable<AppendedEvent>>(events => events.All(_ => _.HistoryWithheld)), Arg.Any<ObserverSubscriberContext>());
}
