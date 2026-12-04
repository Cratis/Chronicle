// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectionWatchdog.when_session_drops;

public class and_reconnect_fails_repeatedly_with_the_highest_jitter : given.a_connection_watchdog_with_repeated_reconnect_failures
{
    void Establish() => _watchDog.Jitter = static () => 1;

    async Task Because()
    {
        _watchDog.Start();
        await _cancellationTokenSource.CancelAsync();
        await _gatedMonitor.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_wait_each_ceiling_without_exceeding_thirty_seconds() => _delays.Skip(2).ShouldEqual([1000, 2000, 4000, 8000, 16000, 30000, 30000]);
    [Fact] void should_keep_retrying_until_shutdown() => _reconnectCalls.ShouldEqual(7);
}
