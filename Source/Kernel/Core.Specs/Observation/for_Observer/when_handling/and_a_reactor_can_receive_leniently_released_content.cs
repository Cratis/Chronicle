// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_a_reactor_can_receive_leniently_released_content : given.an_observer_with_subscription_and_schema_for_event_type
{
    IReactorObserverSubscriber _reactor;
    AppendedEvent _released;

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        _reactor = Substitute.For<IReactorObserverSubscriber>();
        silo.AddProbe(_ => _reactor);
    }

    void Establish()
    {
        _observer.SetSubscription(subscription with { SubscriberType = typeof(IReactorObserverSubscriber) });
        _released = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL);
        ((IDictionary<string, object?>)_released.Content)["ssn"] = string.Empty;
        _eventCompliance.Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>()).Returns([_released]);
        _eventCompliance.ReleaseStrict(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .ThrowsAsync(new MissingEncryptionKey("private-subject"));
        _reactor.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(_released.Context.SequenceNumber));
    }

    async Task Because() => await _observer.Handle("partition", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);

    [Fact]
    async Task should_deliver_the_lenient_release_to_the_reactor() =>
        await _reactor.Received(1).OnNext(Arg.Any<Key>(), Arg.Is<IEnumerable<AppendedEvent>>(_ => _.Single() == _released), Arg.Any<ObserverSubscriberContext>());
}
