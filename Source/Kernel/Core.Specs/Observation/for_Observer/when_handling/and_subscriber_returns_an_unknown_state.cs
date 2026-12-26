// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_subscriber_returns_an_unknown_state : given.an_observer_with_subscription_for_specific_event_type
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
            .Returns(Task.FromResult(new ObserverSubscriberResult(ObserverSubscriberState.None, EventSequenceNumber.Unavailable, [], string.Empty)));
    }

    async Task Because() => await _observer.Handle(EventSourceId, [
        AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL),
        AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)]);

    [Fact] void should_add_failed_partition() => _failedPartitionsState.Partitions.Count().ShouldEqual(1);
    [Fact] void should_fail_at_the_first_unacknowledged_event() => _failedPartitionsState.Partitions.First().Attempts.First().SequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_tell_that_the_state_is_unknown() => _failedPartitionsState.Partitions.First().Attempts.First().Messages.First().ShouldContain("unknown state");
    [Fact] void should_not_move_the_next_event_sequence_number() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
}
