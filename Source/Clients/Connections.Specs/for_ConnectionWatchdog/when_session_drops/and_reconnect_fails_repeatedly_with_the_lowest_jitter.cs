// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectionWatchdog.when_session_drops;

public class and_reconnect_fails_repeatedly_with_the_lowest_jitter : given.a_connection_watchdog_with_repeated_reconnect_failures
{
    void Establish() => _watchDog.Jitter = static () => 0;

    async Task Because()
    {
        _watchDog.Start();
        await _cancellationTokenSource.CancelAsync();
        await _gatedMonitor.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_wait_half_of_each_ceiling_after_failure() => _delays.Skip(2).ShouldEqual([500, 1000, 2000, 4000, 8000, 15000, 15000]);
    [Fact] void should_keep_retrying_until_shutdown() => _reconnectCalls.ShouldEqual(7);
}
