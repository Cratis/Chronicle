// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_a_registry_rejects_the_lookup_before_recovering : given.two_silos
{
    IConnectedClients? _result;

    void Establish()
    {
        // Orleans keeps the constructors internal; the lookup only inspects the exception type.
        var rejection = (OrleansMessageRejectionException)RuntimeHelpers.GetUninitializedObject(typeof(OrleansMessageRejectionException));
        _secondClients.IsConnected(_connection).Returns(Task.FromException<bool>(rejection), Task.FromResult(true));
    }

    async Task Because()
    {
        var timeProvider = new given.ManualTimeProvider();
        var lookup = ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, TimeSpan.FromSeconds(1), timeProvider);
        timeProvider.Advance(TimeSpan.FromMilliseconds(250));
        _result = await lookup.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_find_the_registry_after_it_recovers() => _result.ShouldEqual(_secondClients);
}
