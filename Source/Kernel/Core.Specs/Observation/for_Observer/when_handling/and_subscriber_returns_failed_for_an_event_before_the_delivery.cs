// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_subscriber_returns_failed_for_an_event_before_the_delivery : given.an_observer_with_subscription_for_specific_event_type
{
    const string EventSourceId = "Something";

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            NextEventSequenceNumber = 42UL,
            LastHandledEventSequenceNumber = 41UL
        };
        _subscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "boom") with { FailedPartition = (Key)EventSourceId, FailedAt = 40UL });
    }

    async Task Because() => await _observer.Handle(EventSourceId, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);

    [Fact] void should_record_the_failed_event() => _failedPartitionsState.Partitions.Single().Attempts.Single().SequenceNumber.ShouldEqual((EventSequenceNumber)40UL);
    [Fact] void should_not_advance_the_next_event_sequence_number() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
}
