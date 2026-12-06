// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;

namespace Cratis.Chronicle.Observation.for_NamedClientPresence;

public class when_a_target_is_connected_on_another_silo : given.two_silos_with_clients
{
    NamedClientsState _result;

    void Establish() => _secondClients.IsConnected(new ConnectionId("target")).Returns(true);

    async Task Because() => _result = await _presence.Of(Record("target"));

    [Fact] void should_be_connected() => _result.ShouldEqual(NamedClientsState.Connected);
}
