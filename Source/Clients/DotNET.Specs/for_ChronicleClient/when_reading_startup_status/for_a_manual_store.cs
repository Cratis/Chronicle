// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status;

public class for_a_manual_store : given.a_client_with_a_controlled_kernel
{
    EventStoreStartupStatus _opened;
    EventStoreStartupStatus _registered;
    EventStoreStartupStatus _disconnected;
    EventStoreStartupStatus _reconnected;

    void Establish() => _options.AutoDiscoverAndRegister = false;

    async Task Because()
    {
        var store = await OpenConnected();
        _opened = Read();
        await store.RegisterAll().WaitAsync(_deadline, TimeProvider.System);
        _registered = Read();
        await _connection.Lifecycle.Disconnected().WaitAsync(_deadline, TimeProvider.System);
        _disconnected = Read();
        await _connection.Lifecycle.Connected().WaitAsync(_deadline, TimeProvider.System);
        _reconnected = Read();
    }

    [Fact] void should_await_explicit_registration_after_open() => _opened.State.ShouldEqual(EventStoreStartupState.NotStarted);
    [Fact] void should_record_explicit_registration() => _registered.State.ShouldEqual(EventStoreStartupState.Completed);
    [Fact] void should_invalidate_readiness_on_disconnect() => _disconnected.State.ShouldEqual(EventStoreStartupState.Connecting);
    [Fact] void should_await_explicit_registration_again_after_reconnect() => _reconnected.State.ShouldEqual(EventStoreStartupState.NotStarted);
    [Fact] void should_not_automatically_register_on_reconnect() => _services.Projections.Received(1).Register(Arg.Any<RegisterRequest>());
}
