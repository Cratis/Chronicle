// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_contributing;

public class with_a_pinned_source_that_does_not_exist : a_service_supporting_contributions
{
    const string MissingSource = "missing-source";
    Exception _error;

    void Establish()
    {
        _storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(call => call.Arg<EventStoreName>().Value != MissingSource);
        _storage.ClearReceivedCalls();
    }

    async Task Because() => _error = await Catch.Exception(() => Contribute(MissingSource, Target, EventGenerationDelivery.Pinned));

    [Fact] void should_refuse_the_unregistered_generation() => _error.ShouldBeOfExactType<EventTypeGenerationNotRegisteredForObserver>();
    [Fact] void should_not_register_the_source() => _storage.DidNotReceive().GetEventStore(MissingSource);
}
