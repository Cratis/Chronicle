// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

[PerFactSpecificationLifecycle]
public class and_no_delivered_event_follows_the_last_successful_one : given.an_observer_with_subscription_for_specific_event_type
{
    const string EventSourceId = "Something";

    void Establish() => _stateStorage.State = _stateStorage.State with
    {
        NextEventSequenceNumber = 42UL,
        LastHandledEventSequenceNumber = 41UL
    };

    [Theory]
    [InlineData(43UL)]
    [InlineData(50UL)]
    public async Task should_record_the_failure_at_the_last_delivered_event(ulong lastSuccessful)
    {
        _subscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(lastSuccessful, "boom"));

        await _observer.Handle(EventSourceId, [
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL),
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)]);

        _failedPartitionsState.Partitions.Single().Attempts.Single().SequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
    }
}
