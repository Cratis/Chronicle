// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_connection_is_re_established;

public class and_registrations_are_left_to_the_event_store : given.a_registered_delegate
{
    void Establish() => _connectionLifecycle.IsConnected.Returns(true);

    void Because()
    {
        _connectionLifecycle.OnDisconnected += Raise.Event<Disconnected>();
        _connectionLifecycle.OnConnected += Raise.Event<Connected>();
    }

    [Fact] void should_not_register_the_reactor_again_by_itself() => _definitions.Count.ShouldEqual(1);
}
