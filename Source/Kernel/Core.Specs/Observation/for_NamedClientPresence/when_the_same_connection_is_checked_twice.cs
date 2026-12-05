// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;

namespace Cratis.Chronicle.Observation.for_NamedClientPresence;

public class when_the_same_connection_is_checked_twice : given.two_silos_with_clients
{
    async Task Because()
    {
        await _presence.Of(Record("target"));
        await _presence.Of(Record("target"));
    }

    [Fact] async Task should_look_it_up_once() => await _firstClients.Received(1).IsConnected(new ConnectionId("target"));
}
