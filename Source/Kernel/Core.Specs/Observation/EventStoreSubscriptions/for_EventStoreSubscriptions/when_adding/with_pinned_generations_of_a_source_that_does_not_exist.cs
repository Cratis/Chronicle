// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_pinned_generations_of_a_source_that_does_not_exist : given.a_pinned_registration
{
    void Establish()
    {
        _eventStores.Remove("source");
        _storage.ClearReceivedCalls();
    }

    async Task Because() => _error = await Catch.Exception(() => _service.Add(_request));

    [Fact] void should_refuse_the_registration() => _error.ShouldBeOfExactType<EventTypeGenerationNotRegisteredForObserver>();
    [Fact] void should_not_ask_for_the_storage_of_the_source() => _storage.DidNotReceive().GetEventStore("source");
    [Fact] void should_not_append_any_registration() => RegistrationEvents().ShouldEqual(0);
}
