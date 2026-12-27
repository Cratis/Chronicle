// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_an_exact_registration_added_after_a_batch : given.a_subscriber_to_a_source_registered_under_another_casing
{
    string _firstInbox;

    void Establish() => _history.Commit(_definition);

    async Task Because()
    {
        await Forward();
        _firstInbox = _inboxKey;
        _history.Commit(_definition with { SourceEventStore = "Orders" });
        await Forward();
    }

    [Fact] void should_forward_to_the_written_inbox_before_the_change() => _firstInbox.ShouldContain("inbox-orders");
    [Fact] void should_forward_to_the_new_inbox_after_the_change() => _inboxKey.ShouldContain("inbox-Orders");
    [Fact] void should_forward_both_batches() => AppendCalls().ShouldEqual(2);
}
