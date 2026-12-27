// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_definition_naming_the_source_exactly : given.a_subscriber_to_a_source_registered_under_another_casing
{
    async Task Establish()
    {
        await _history.Store.Save(_definition with { SourceEventStore = "Orders" });
        _events = [_events[0] with
        {
            Context = _events[0].Context with
            {
                Occurred = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                CorrelationId = new(Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff"))
            }
        }];
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_to_the_inbox_of_that_name() => _inboxKey.ShouldContain("inbox-Orders");
    [Fact] void should_keep_the_key_events_were_already_forwarded_with() => ForwardingKeys().Single().Value.ShouldEqual("event-store-subscription:8FB6D73649E269ADD4C8167844A38F3A181BAC9B47FAD8E93B18AE9A7D333E87");
    [Fact] void should_not_read_the_registered_event_stores() => _storage.DidNotReceive().GetEventStores();
}
