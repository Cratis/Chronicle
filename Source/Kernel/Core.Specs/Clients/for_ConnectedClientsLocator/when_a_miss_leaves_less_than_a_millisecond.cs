// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectedClientsLocator;

public class when_a_miss_leaves_less_than_a_millisecond : given.two_silos
{
    static readonly TimeSpan _window = TimeSpan.FromMilliseconds(100);
    static readonly TimeSpan _remainder = TimeSpan.FromTicks(TimeSpan.TicksPerMillisecond / 2);
    readonly given.ManualTimeProvider _timeProvider = new();

    void Establish() => _firstClients.IsConnected(_connection).Returns(
        _ => MissAfter(_window - _remainder),
        _ => MissAfter(_remainder));

    async Task Because() =>
        await ConnectedClientsLocator.FindWithin(_grainFactory, _first, _connection, _window, _timeProvider).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);

    [Fact] void should_not_probe_again_in_the_fractional_remainder() => _ = _firstClients.Received(1).IsConnected(_connection);

    bool MissAfter(TimeSpan elapsed)
    {
        _timeProvider.Advance(elapsed);
        return false;
    }
}
