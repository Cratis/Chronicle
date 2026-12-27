// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_both_casings_registered_and_a_definition_naming_the_source_exactly : given.a_subscriber_to_a_source_registered_under_another_casing
{
    async Task Establish()
    {
        await _history.Store.Save(_definition with { SourceEventStore = "Orders" });
        _storage.GetEventStores().Returns(["Orders", "orders", "Lobby"]);
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_the_event_once() => AppendCalls().ShouldEqual(1);
    [Fact] void should_forward_to_the_inbox_of_that_name() => _inboxKey.ShouldContain("inbox-Orders");
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
