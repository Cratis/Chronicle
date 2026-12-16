// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_the_registry_knows_the_connection_only_after_a_while : given.two_silos
{
    IConnectedClients? _result;

    void Establish() => _firstClients.IsConnected(_connection).Returns(false, false, true);

    async Task Because() => _result = await ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, TimeSpan.FromSeconds(10), TimeProvider.System);

    [Fact] void should_find_the_registry_once_it_knows_the_connection() => _result.ShouldEqual(_firstClients);
}
