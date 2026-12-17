// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_the_registry_knows_the_connection_only_after_a_while : given.two_silos
{
    IConnectedClients? _result;

    void Establish() => _secondClients.IsConnected(_connection).Returns(false, true);

    async Task Because()
    {
        var timeProvider = new given.ManualTimeProvider();
        var lookup = ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, TimeSpan.FromSeconds(1), timeProvider);
        timeProvider.Advance(TimeSpan.FromMilliseconds(250));
        _result = await lookup.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_find_the_registry_once_it_knows_the_connection() => _result.ShouldEqual(_secondClients);
}
