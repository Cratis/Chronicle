// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_a_buffered_write_fails_before_the_last_handled_event : given.an_observer_with_subscription_for_specific_event_type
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
            .Returns(ObserverSubscriberResult.Failed(42UL, "boom") with { FailedPartition = (Key)EventSourceId, FailedAt = 40UL });
    }

    async Task Because() => await _observer.Handle(EventSourceId, [
        AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL),
        AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)]);

    [Fact] void should_record_the_failure_at_the_buffered_event() => _failedPartitionsState.Partitions.Single().Attempts.Single().SequenceNumber.ShouldEqual((EventSequenceNumber)40UL);
}
