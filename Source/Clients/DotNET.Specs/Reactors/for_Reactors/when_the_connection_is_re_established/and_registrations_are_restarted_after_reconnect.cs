// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_connection_is_re_established;

public class and_registrations_are_restarted_after_reconnect : given.a_registered_delegate
{
    void Establish()
    {
        _connectionLifecycle.IsConnected.Returns(true);
        _reactors.RegisterAgainAfterReconnect();
    }

    void Because()
    {
        _connectionLifecycle.OnDisconnected += Raise.Event<Disconnected>();
        _connectionLifecycle.OnConnected += Raise.Event<Connected>();
    }

    [Fact] void should_register_the_reactor_on_the_new_connection() => _definitions.Count.ShouldEqual(2);
    [Fact] void should_register_the_same_reactor() => _definitions.TrueForAll(_ => _.ReactorId == "bridge").ShouldBeTrue();
}
