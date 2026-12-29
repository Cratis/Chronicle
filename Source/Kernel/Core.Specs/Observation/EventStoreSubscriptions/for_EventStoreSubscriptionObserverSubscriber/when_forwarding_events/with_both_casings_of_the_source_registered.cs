// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_both_casings_of_the_source_registered : given.a_subscriber_to_a_source_registered_under_another_casing
{
    async Task Establish()
    {
        await _history.Store.Save(_definition);
        _storage.GetEventStores().Returns(["Orders", "orders", "Lobby"]);
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_not_forward_the_event() => AppendCalls().ShouldEqual(0);
    [Fact] void should_fail_the_partition() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_acknowledge_the_event() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_name_the_written_casing() => string.Concat(_result.ExceptionMessages).ShouldContain("'orders'");
    [Fact] void should_name_the_observed_casing() => string.Concat(_result.ExceptionMessages).ShouldContain("'Orders'");
}
