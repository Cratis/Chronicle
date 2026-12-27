// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_one_of_three_casings_not_proven_to_open_the_same_database : given.a_subscriber_to_a_source_registered_under_another_casing
{
    void Establish()
    {
        _history.Commit(_definition);
        _storage.GetEventStores().Returns(["Orders", "orders", "ORDERS", "Lobby"]);
        _storage.CompareNamespaceDatabases(Arg.Any<EventStoreName>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(NamespaceDatabaseComparison.Same);
    }

    [Theory]
    [InlineData(NamespaceDatabaseComparison.Different)]
    [InlineData(NamespaceDatabaseComparison.Unknown)]
    public async Task should_refuse_to_forward(NamespaceDatabaseComparison comparison)
    {
        _storage.CompareNamespaceDatabases("Orders", "ORDERS", "Default").Returns(comparison);

        _result = await Forward();

        _result.State.ShouldEqual(ObserverSubscriberState.Failed);
        AppendCalls().ShouldEqual(0);
    }
}
