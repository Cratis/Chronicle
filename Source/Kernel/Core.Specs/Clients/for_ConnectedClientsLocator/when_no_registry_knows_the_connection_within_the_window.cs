// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_no_registry_knows_the_connection_within_the_window : given.two_silos
{
    IConnectedClients? _result;
    bool _completedEarly;

    async Task Because()
    {
        var timeProvider = new given.ManualTimeProvider();
        var window = TimeSpan.FromMilliseconds(100);
        var lookup = ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, window, timeProvider);
        _completedEarly = lookup.IsCompleted;
        timeProvider.Advance(window);
        _result = await lookup.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_wait_for_a_chance_to_retry() => _completedEarly.ShouldBeFalse();
    [Fact] void should_find_nothing_when_the_window_ends_before_the_next_retry() => _result.ShouldBeNull();
}
