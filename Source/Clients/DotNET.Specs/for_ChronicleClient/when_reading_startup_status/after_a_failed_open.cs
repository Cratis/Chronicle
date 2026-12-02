// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class after_a_failed_open : given.a_client_with_a_controlled_kernel
{
    readonly InvalidOperationException _failure = new();
    Exception _caught;
    EventStoreStartupStatus _failed;
    EventStoreStartupStatus _recovered;

    void Establish() => _connection.Connect().Returns(_ => Task.FromException(_failure), _ => _connection.Lifecycle.Connected());

    async Task Because()
    {
        _caught = await Catch.Exception(() => Open().WaitAsync(_deadline, TimeProvider.System));
        _failed = Read();
        await Open().WaitAsync(_deadline, TimeProvider.System);
        _recovered = Read();
    }

    [Fact] void should_preserve_the_open_exception() => _caught.ShouldBeSame(_failure);
    [Fact] void should_retain_the_failure_until_another_open() => _failed.State.ShouldEqual(EventStoreStartupState.Failed);
    [Fact] void should_not_expose_pending_work_for_the_failed_open() => _failed.PendingArtifacts.ShouldBeEmpty();
    [Fact] void should_recover_on_the_next_open() => _recovered.State.ShouldEqual(EventStoreStartupState.Completed);
}
