// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_an_empty_namespace_gains_data : given.a_startup_task
{
    void Establish() => _namespaceStorage.HasPersistedState().Returns(Task.FromResult(false), Task.FromResult(true));

    Task Because() => Execute().WaitAsync(TimeSpan.FromSeconds(30));

    [Fact] async Task should_probe_the_namespace_again_in_the_background() => await _namespaceStorage.Received(2).HasPersistedState();
    [Fact] async Task should_rehydrate_event_sequences() => await _eventSequences.Received(1).Rehydrate();
}
