// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_second_store_registered_between_batches : given.a_subscriber_to_a_source_registered_under_another_casing
{
    int _firstBatchAppends;

    void Establish() => _history.Commit(_definition);

    async Task Because()
    {
        await Forward();
        _firstBatchAppends = AppendCalls();
        _storage.GetEventStores().Returns(["Orders", "orders", "Lobby"]);
        _result = await Forward();
    }

    [Fact] void should_forward_only_before_the_source_becomes_ambiguous() =>
        (_firstBatchAppends, AppendCalls(), _result.State).ShouldEqual((1, 1, ObserverSubscriberState.Failed));
}
