// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_both_casings_opening_the_same_database : given.a_subscriber_to_a_source_registered_under_another_casing
{
    protected override EventStoreNamespaceName SourceNamespace => "warehouse";

    void Establish()
    {
        _history.Commit(_definition);
        _storage.GetEventStores().Returns(["Orders", "orders", "Lobby"]);
        _storage.CompareNamespaceDatabases("Orders", "Orders", "warehouse").Returns(NamespaceDatabaseComparison.Same);
        _storage.CompareNamespaceDatabases("Orders", "orders", "warehouse").Returns(NamespaceDatabaseComparison.Same);
        _events = [_events[0] with { Context = _events[0].Context with { Namespace = "warehouse" } }];
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_forward_once() => AppendCalls().ShouldEqual(1);
    [Fact] void should_forward_to_the_written_inbox() => _inboxKey.ShouldContain("inbox-orders");
}
