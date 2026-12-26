// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_contributing;

public class with_a_pinned_source_registered_in_two_other_casings : a_service_supporting_contributions
{
    const string WrittenSource = "orders";
    Exception _error;

    void Establish()
    {
        _eventStores.AddRange(["Orders", "ORDERS"]);
        _storage.ClearReceivedCalls();
    }

    async Task Because() => _error = await Catch.Exception(() => Contribute(WrittenSource, Target, EventGenerationDelivery.Pinned));

    [Fact] void should_not_blame_the_event_type() => (_error is null or EventTypeGenerationNotRegisteredForObserver).ShouldBeFalse();
    [Fact] void should_name_the_written_source() => _error.Message.ShouldContain("'orders'");
    [Fact] void should_say_that_several_casings_are_registered() => _error.Message.ShouldContain("more than one is registered under the same name in another casing");
    [Fact] void should_not_disclose_the_registered_names() => (_error.Message.Contains("Orders") || _error.Message.Contains("ORDERS")).ShouldBeFalse();
    [Fact] void should_not_register_the_written_name() => _storage.DidNotReceive().GetEventStore(WrittenSource);
    [Fact] void should_not_append_any_contribution() => _eventSequence.ReceivedCalls().ShouldBeEmpty();
}
