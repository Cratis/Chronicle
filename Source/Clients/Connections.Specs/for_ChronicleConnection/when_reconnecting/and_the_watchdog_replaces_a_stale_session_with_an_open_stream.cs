// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

public class and_the_watchdog_replaces_a_stale_session_with_an_open_stream : given.a_connection_with_several_endpoints
{
    given.a_keep_alive_stream_that_fails_when_disposed _stale;

    protected override bool WatchdogTicksQuickly => true;

    async Task Because()
    {
        // The first endpoint heartbeats once and then goes silent with its call still open.
        _stale = new();
        _streams[_a] = () => _stale;
        _streams[_b] = Healthy;
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // The keep-alive goes stale, so the watchdog replaces the session. Replacing it ends the old call.
        _time.Advance(TimeSpan.FromMinutes(5));
        await AdvanceWatchdogThroughFirstReconnectAttempt();
        await WaitUntil(() => _servedBy.Count == 2 && _isConnected);

        await TickWatchdog();
        await TickWatchdog();
        await TickWatchdog();
    }

    [Fact] void should_have_ended_the_stale_stream() => _stale.Disposals.ShouldEqual(1);
    [Fact] void should_still_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_reconnect_exactly_once() => _servedBy.Count.ShouldEqual(2);
    [Fact] void should_report_the_disconnect_once() => _disconnectedCalls.ShouldEqual(1);
}
