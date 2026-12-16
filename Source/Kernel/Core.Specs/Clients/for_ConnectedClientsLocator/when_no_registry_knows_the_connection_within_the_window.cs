// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_no_registry_knows_the_connection_within_the_window : given.two_silos
{
    IConnectedClients? _result;

    async Task Because() => _result = await ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, TimeSpan.FromMilliseconds(300), TimeProvider.System);

    [Fact] void should_find_nothing() => _result.ShouldBeNull();
    [Fact] void should_have_looked_more_than_once() => _firstClients.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IConnectedClients.IsConnected)).ShouldBeGreaterThan(1);
}
