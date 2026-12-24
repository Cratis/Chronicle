// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_row_for_another_source_and_a_live_registration : given.a_subscriber_without_a_published_row
{
    async Task Establish()
    {
        var elsewhere = _definition with { SourceEventStore = "other-source" };
        _history.Commit(_definition);
        _history.Commit(elsewhere);
        _history.Commit(_definition);
        await _history.Store.Save(elsewhere);
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_the_event_once() => AppendCalls().ShouldEqual(1);
    [Fact] void should_forward_at_the_generation_of_the_registration() => ForwardedType().ShouldEqual(new EventType("event-type-1", 1));
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_the_forwarded_event() => _result.LastSuccessfulObservation.ShouldEqual(_events[^1].Context.SequenceNumber);
}
