// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

/// <summary>
/// The subscription can be what registered the source, before the source itself was used.
/// </summary>
public class with_only_the_written_casing_of_the_source_registered : given.a_subscriber_to_a_source_registered_under_another_casing
{
    async Task Establish()
    {
        await _history.Store.Save(_definition);
        _storage.GetEventStores().Returns(["orders", "Lobby"]);
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_the_event_once() => AppendCalls().ShouldEqual(1);
    [Fact] void should_forward_to_the_inbox_of_the_written_name() => _inboxKey.ShouldContain("inbox-orders");
}
