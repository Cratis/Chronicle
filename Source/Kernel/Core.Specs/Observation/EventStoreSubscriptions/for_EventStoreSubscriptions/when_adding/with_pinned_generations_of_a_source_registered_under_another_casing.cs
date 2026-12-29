// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_pinned_generations_of_a_source_registered_under_another_casing : given.a_pinned_registration
{
    void Establish()
    {
        _request.Subscriptions.Single().SourceEventStore = "Source";
        _storage.ClearReceivedCalls();
    }

    async Task Because() => await _service.Add(_request);

    [Fact] void should_keep_the_source_as_written() => AddedEvent().SourceEventStore.Value.ShouldEqual("Source");
    [Fact] void should_not_register_the_written_name() => _storage.DidNotReceive().GetEventStore("Source");
}
