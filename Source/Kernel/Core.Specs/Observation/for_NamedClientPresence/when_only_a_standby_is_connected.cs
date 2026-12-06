// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;

namespace Cratis.Chronicle.Observation.for_NamedClientPresence;

public class when_only_a_standby_is_connected : given.two_silos_with_clients
{
    NamedClientsState _result;

    void Establish() => _firstClients.IsConnected(new ConnectionId("standby")).Returns(true);

    async Task Because() => _result = await _presence.Of(Record("target", Standby("standby")));

    [Fact] void should_be_connected() => _result.ShouldEqual(NamedClientsState.Connected);
}
