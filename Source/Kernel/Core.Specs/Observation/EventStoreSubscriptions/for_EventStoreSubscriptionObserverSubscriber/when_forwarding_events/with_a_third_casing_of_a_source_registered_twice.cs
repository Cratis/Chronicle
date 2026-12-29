// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_third_casing_of_a_source_registered_twice : given.a_subscriber_to_a_source_registered_under_another_casing
{
    async Task Establish()
    {
        await _history.Store.Save(_definition);
        _storage.GetEventStores().Returns(["Orders", "ORDERS", "Lobby"]);
    }

    async Task Because() => _result = await Forward();

    [Fact] void should_not_forward_the_event() => AppendCalls().ShouldEqual(0);
    [Fact] void should_fail_the_partition() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_list_the_other_registered_casing() => string.Join('\n', _result.ExceptionMessages).ShouldContain("'ORDERS'");
    [Fact] void should_say_which_name_to_use() => string.Join('\n', _result.ExceptionMessages).ShouldContain("exactly as the event store the events come from: 'Orders'");
    [Fact] void should_say_what_to_do_with_a_subscription_that_was_replaced() => string.Join('\n', _result.ExceptionMessages).ShouldContain("remove this one");
    [Fact] void should_not_acknowledge_the_event() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
