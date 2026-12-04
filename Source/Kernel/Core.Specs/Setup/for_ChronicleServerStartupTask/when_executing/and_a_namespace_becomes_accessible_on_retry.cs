// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_a_namespace_becomes_accessible_on_retry : given.a_startup_task
{
    void Establish()
    {
        var inaccessible = Task.FromException<bool>(new IOException());
        _namespaceStorage.HasPersistedState().Returns(inaccessible, inaccessible, Task.FromResult(true));
    }

    Task Because() => Execute().WaitAsync(TimeSpan.FromSeconds(30));

    [Fact] void should_complete_startup() => _bootstrapClientsEnsured.ShouldBeTrue();
    [Fact] async Task should_probe_after_recovery_and_again_on_the_deferred_retry() => await _namespaceStorage.Received(3).HasPersistedState();
    [Fact] async Task should_resume_the_jobs_once_accessible() => await _jobsManager.Received(1).Rehydrate();
    [Fact] async Task should_rehydrate_event_sequences_once_accessible() => await _eventSequences.Received(1).Rehydrate();
}
