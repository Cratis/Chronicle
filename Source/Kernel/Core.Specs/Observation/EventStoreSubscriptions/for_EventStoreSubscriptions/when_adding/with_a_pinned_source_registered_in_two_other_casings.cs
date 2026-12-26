// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_a_pinned_source_registered_in_two_other_casings : given.a_pinned_registration
{
    void Establish()
    {
        _request.Subscriptions.Single().SourceEventStore = "orders";
        _eventStores.AddRange(["Orders", "ORDERS"]);
        _storage.ClearReceivedCalls();
    }

    async Task Because() => _error = await Catch.Exception(() => _service.Add(_request));

    [Fact] void should_not_blame_the_event_type() => (_error is null or EventTypeGenerationNotRegisteredForObserver).ShouldBeFalse();
    [Fact] void should_name_the_subscription_and_the_written_source() => (_error.Message.Contains("'subscription'"), _error.Message.Contains("'orders'")).ShouldEqual((true, true));
    [Fact] void should_say_that_several_casings_are_registered() => _error.Message.ShouldContain("more than one is registered under the same name in another casing");
    [Fact] void should_not_disclose_the_registered_names() => (_error.Message.Contains("Orders") || _error.Message.Contains("ORDERS")).ShouldBeFalse();
    [Fact] void should_not_register_the_written_name() => _storage.DidNotReceive().GetEventStore("orders");
    [Fact] void should_not_append_any_registration() => RegistrationEvents().ShouldEqual(0);
}
