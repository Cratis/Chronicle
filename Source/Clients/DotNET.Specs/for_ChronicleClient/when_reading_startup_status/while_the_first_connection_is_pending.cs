// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class while_the_first_connection_is_pending : given.a_client_with_a_controlled_kernel
{
    readonly TaskCompletionSource _connecting = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventStoreStartupStatus _during;
    EventStoreStartupStatus _after;
    EventStoreStartupStatus _otherNamespace;
    EventStoreStartupStatus _otherMode;

    void Establish() => _connection.Connect().Returns(async _ =>
    {
        _connecting.TrySetResult();
        await _release.Task;
    });

    async Task Because()
    {
        var opening = Open();
        await _connecting.Task.WaitAsync(_deadline, TimeProvider.System);
        (_during, _otherNamespace, _otherMode) = await Task.Run(() => (Read(), Read(@namespace: "other"), Read(RegistrationMode.AtDeployment))).WaitAsync(_deadline, TimeProvider.System);
        _release.SetResult();
        await opening.WaitAsync(_deadline, TimeProvider.System);
        _after = Read();
    }

    void Destroy() => _release.TrySetResult();

    [Fact] void should_return_connecting_before_the_connect_resolves() => _during.State.ShouldEqual(EventStoreStartupState.Connecting);
    [Fact] void should_stay_connecting_if_connect_returns_without_a_connection() => _after.State.ShouldEqual(EventStoreStartupState.Connecting);
    [Fact] void should_not_mix_namespaces() => _otherNamespace.State.ShouldEqual(EventStoreStartupState.NotStarted);
    [Fact] void should_not_mix_registration_modes() => _otherMode.State.ShouldEqual(EventStoreStartupState.NotStarted);
    [Fact] void should_not_start_another_connection() => _connection.Received(1).Connect();
}
