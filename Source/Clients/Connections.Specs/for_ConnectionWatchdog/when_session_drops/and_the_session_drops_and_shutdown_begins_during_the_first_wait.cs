// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectionWatchdog.when_session_drops;

public class and_the_session_drops_and_shutdown_begins_during_the_first_wait : given.a_connection_watchdog
{
    void Establish()
    {
        HoldMonitorAtDelay(2);
        _time.Advance(TimeSpan.FromSeconds(6));
    }

    async Task Because()
    {
        _watchDog.Start();
        await _cancellationTokenSource.CancelAsync();
        await _gatedMonitor.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_not_attempt_to_reconnect() => _reconnectCalls.ShouldEqual(0);
}
