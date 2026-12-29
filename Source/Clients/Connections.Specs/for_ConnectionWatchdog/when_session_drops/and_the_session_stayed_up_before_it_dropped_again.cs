// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectionWatchdog.when_session_drops;

public class and_the_session_stayed_up_before_it_dropped_again : given.a_connection_watchdog
{
    const int PollMilliseconds = 1000;

    void Establish()
    {
        _sessionDropped = () =>
        {
            // The second session was up for longer than the flap window when it dropped.
            if (_sessionDroppedCalls == 2)
            {
                _time.Advance(TimeSpan.FromSeconds(31));
            }

            return Task.CompletedTask;
        };

        _reconnect = () =>
        {
            _watchDog.NotifyKeepAlive();
            if (_reconnectCalls < 3)
            {
                _watchDog.RequestReconnect();
            }
            else
            {
                _reconnected.TrySetResult();
            }

            return Task.CompletedTask;
        };
        _watchDog.RequestReconnect();
    }

    async Task Because()
    {
        _watchDog.Start();
        await _reconnected.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _cancellationTokenSource.CancelAsync();
    }

    [Fact] void should_start_over_with_the_short_wait_after_a_healthy_session() =>
        _delays.Where(delay => delay != PollMilliseconds).ShouldContainOnly(500, 500, 1500);
}
