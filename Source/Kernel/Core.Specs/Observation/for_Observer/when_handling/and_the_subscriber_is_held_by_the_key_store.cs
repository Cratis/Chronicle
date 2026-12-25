// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_subscriber_is_held_by_the_key_store : given.an_observer_with_subscription_for_specific_event_type
{
    void Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            NextEventSequenceNumber = 42UL,
            LastHandledEventSequenceNumber = 41UL
        };
        _subscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "held") with { Kind = FailureKind.ProtectedContentUnavailable });
    }

    async Task Because() => await _observer.Handle("Something", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);

    [Fact] void should_wait_for_the_key_store() => _failedPartitionsState.Partitions.Single().LastAttempt.Kind.ShouldEqual(FailureKind.ProtectedContentUnavailable);
    [Fact] void should_wait_at_the_held_event() => _failedPartitionsState.Partitions.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
}
