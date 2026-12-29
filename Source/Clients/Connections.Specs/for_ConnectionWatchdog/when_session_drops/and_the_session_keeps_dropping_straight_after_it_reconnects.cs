// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectionWatchdog.when_session_drops;

public class and_the_session_keeps_dropping_straight_after_it_reconnects : given.a_connection_watchdog
{
    const int PollMilliseconds = 1000;

    void Establish()
    {
        _reconnect = () =>
        {
            _watchDog.NotifyKeepAlive();
            if (_reconnectCalls < 4)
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

    /// <summary>With the jitter at one half: half a second first, then each backoff lands in the upper half of its ceiling (2 s, 4 s, 8 s).</summary>
    [Fact] void should_wait_longer_before_each_reconnect_of_a_session_that_drops_again() =>
        _delays.Where(delay => delay != PollMilliseconds).ShouldContainOnly(500, 1500, 3000, 6000);

    [Fact] void should_reconnect_every_time() => _reconnectCalls.ShouldEqual(4);
}
