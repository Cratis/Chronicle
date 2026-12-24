// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Reactors.Clients;
using NSubstitute.ExceptionExtensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_key_store_cannot_answer_for_a_client_reactor : given.an_observer_with_subscription_and_schema_for_event_type
{
    readonly IReactorObserverSubscriber _reactor = Substitute.For<IReactorObserverSubscriber>();

    async Task Establish()
    {
        _silo.AddProbe(_ => _reactor);
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, new ConnectedClient { ConnectionId = "A" });
        _reactor.ClearReceivedCalls();
        _eventCompliance.ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .ThrowsAsync(new ProtectedContentUnavailable(event_type.Id, 42UL));
    }

    async Task Because() => await _observer.Handle("Something", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);

    [Fact] void should_wait_for_the_key_store() => _failedPartitionsState.Partitions.Single().LastAttempt.Kind.ShouldEqual(FailureKind.ProtectedContentUnavailable);
    [Fact] void should_wait_at_the_held_event() => _failedPartitionsState.Partitions.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_not_call_the_reactor() => _reactor.ReceivedCalls().ShouldBeEmpty();
}
