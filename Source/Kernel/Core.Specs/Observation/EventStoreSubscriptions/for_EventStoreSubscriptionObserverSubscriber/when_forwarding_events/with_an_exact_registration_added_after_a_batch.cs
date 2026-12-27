// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_an_exact_registration_added_after_a_batch : given.a_subscriber_to_a_source_registered_under_another_casing
{
    readonly Dictionary<string, IEventSequence> _inboxes = [];
    (int Written, int Exact) _before;
    (int Written, int Exact) _after;

    protected override IEventSequence InboxFor(string key) => _inboxes[key] = CreateInbox();

    void Establish() => _history.Commit(_definition);

    async Task Because()
    {
        await Forward();
        _before = Appends();
        _history.Commit(_definition with { SourceEventStore = "Orders" });
        await Forward();
        _after = Appends();
    }

    [Fact] void should_forward_to_the_written_inbox_before_the_change() => _before.ShouldEqual((1, 0));
    [Fact] void should_forward_to_the_new_inbox_after_the_change() => _after.ShouldEqual((1, 1));

    (int Written, int Exact) Appends() => (AppendsTo("inbox-orders"), AppendsTo("inbox-Orders"));

    int AppendsTo(string inbox) => _inboxes
        .Where(entry => entry.Key.Contains(inbox, StringComparison.Ordinal))
        .Sum(entry => entry.Value.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IEventSequence.AppendForwardedFromSubscription)));
}
