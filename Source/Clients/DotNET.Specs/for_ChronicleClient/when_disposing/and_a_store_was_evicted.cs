// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing;

public class and_a_store_was_evicted : Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status.given.a_client_with_a_controlled_kernel
{
    EventStore _store;

    async Task Establish()
    {
        _store = (EventStore)await OpenConnected();
        _client.EvictEventStores();
    }

    void Because() => _client.Dispose();

    [Fact] void should_end_the_lifetime_of_the_evicted_store() => _store.ClientLifetime.IsCancellationRequested.ShouldBeTrue();
    [Fact] void should_end_the_lifetime_of_its_reducers() => ((Reducers.Reducers)_store.Reducers).ClientLifetime.IsCancellationRequested.ShouldBeTrue();
    [Fact] void should_end_the_lifetime_of_its_reactors() => ((Reactors.Reactors)_store.Reactors).ClientLifetime.IsCancellationRequested.ShouldBeTrue();
}
