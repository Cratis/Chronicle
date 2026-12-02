// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectionWatchdog.when_session_drops;

public class and_the_first_attempt_is_delayed_by_the_jitter : given.a_connection_watchdog
{
    int _reconnectCallsBeforeDelayCompleted;

    void Establish()
    {
        HoldMonitorAtDelay(2);
        _watchDog.Jitter = static () => 0.375;
        _reconnect = _cancellationTokenSource.CancelAsync;
        _time.Advance(TimeSpan.FromSeconds(6));
    }

    async Task Because()
    {
        _watchDog.Start();
        _reconnectCallsBeforeDelayCompleted = _reconnectCalls;
        _releaseDelay.SetResult();
        await _gatedMonitor.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_poll_then_wait_the_jitter_fraction_of_one_second() => _delays.ShouldEqual([1000, 375]);
    [Fact] void should_not_reconnect_while_the_delay_is_pending() => _reconnectCallsBeforeDelayCompleted.ShouldEqual(0);
    [Fact] void should_reconnect_after_the_delay() => _reconnectCalls.ShouldEqual(1);
}
