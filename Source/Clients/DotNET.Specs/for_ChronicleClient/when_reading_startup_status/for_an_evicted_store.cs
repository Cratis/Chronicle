// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class for_an_evicted_store : given.a_client_with_a_controlled_kernel
{
    EventStoreStartupStatus _before;
    EventStoreStartupStatus _after;

    async Task Establish()
    {
        await OpenConnected();
        _before = Read();
    }

    void Because()
    {
        _client.EvictEventStores();
        _after = Read();
    }

    [Fact] void should_not_mutate_the_snapshot_already_taken() => _before.State.ShouldEqual(EventStoreStartupState.Completed);
    [Fact] void should_forget_readiness() => _after.State.ShouldEqual(EventStoreStartupState.NotStarted);
    [Fact] void should_forget_projection_evidence() => _after.LastSuccessfulProjectionInteraction.ShouldBeNull();
}
