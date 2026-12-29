// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_missing_row_and_an_unreadable_history : given.a_subscriber_without_a_published_row
{
    void Establish()
    {
        _history.Commit(_definition);
        _history.FailRead = true;
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_not_forward() => AppendCalls().ShouldEqual(0);
    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_acknowledge_the_event() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
