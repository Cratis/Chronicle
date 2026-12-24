// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_subscriber_is_a_client_reactor : given.an_observer_with_subscription_and_schema_for_event_type
{
    async Task Establish()
    {
        _silo.AddProbe(_ => Substitute.For<IReactorObserverSubscriber>());
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, new ConnectedClient { ConnectionId = "A" });
        _eventCompliance.ClearReceivedCalls();
    }

    async Task Because() => await _observer.Handle("Something", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);

    [Fact] void should_release_for_delivery() =>
        _eventCompliance.Received(1).ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>());
}
