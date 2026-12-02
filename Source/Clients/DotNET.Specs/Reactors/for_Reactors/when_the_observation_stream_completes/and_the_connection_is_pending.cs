// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_completes;

public class and_the_connection_is_pending : given.a_reactor_reconnecting_asynchronously
{
    bool _returnedWhileConnecting;
    int _registrationsWhileConnecting;

    async Task Because()
    {
        var reconnect = await StartReconnect();
        _returnedWhileConnecting = !reconnect.IsCompleted;
        _registrationsWhileConnecting = _registrationsAfterCompletion + ReconnectedRegistrations;
        _connectionEstablished.SetResult(_reconnectedServices);
        await reconnect.WaitAsync(Deadline);
    }

    [Fact] void should_return_control_while_connecting() => _returnedWhileConnecting.ShouldBeTrue();
    [Fact] void should_not_read_the_synchronous_services() => _ = _servicesAccessor.DidNotReceive().Services;
    [Fact] void should_not_register_until_connected() => _registrationsWhileConnecting.ShouldEqual(0);
    [Fact] void should_register_once_on_the_new_connection() => ReconnectedRegistrations.ShouldEqual(1);
}
