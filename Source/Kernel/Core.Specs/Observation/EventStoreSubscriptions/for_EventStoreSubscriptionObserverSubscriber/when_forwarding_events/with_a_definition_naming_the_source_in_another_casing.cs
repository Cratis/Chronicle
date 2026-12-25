// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_definition_naming_the_source_in_another_casing : given.a_subscriber_to_a_source_registered_under_another_casing
{
    async Task Establish() => await _history.Store.Save(_definition);

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_the_event_once() => AppendCalls().ShouldEqual(1);
    [Fact] void should_forward_to_the_inbox_of_the_written_name() => _inboxKey.ShouldContain("inbox-orders");
    [Fact] void should_not_register_the_written_name() => _storage.DidNotReceive().GetEventStore("orders");
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_the_forwarded_event() => _result.LastSuccessfulObservation.ShouldEqual(_events[^1].Context.SequenceNumber);
}
