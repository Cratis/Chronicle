// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_reconnecting;

public class and_the_lifecycle_is_invalidated_with_an_open_stream : given.a_connection_with_several_endpoints
{
    given.a_keep_alive_stream_that_fails_when_disposed _first;

    protected override bool WatchdogTicksQuickly => true;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    async Task Because()
    {
        _first = new();
        var streams = 0;
        _streams[_a] = () => ++streams == 1 ? _first : Healthy();
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // The session is invalidated while its stream is still open, and a new one is started at once. Replacing
        // the attempt ends the old call before its subscription is disposed.
        await _lifecycle.Disconnected();
        await StartConnecting().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await WaitUntil(() => _servedBy.Count == 2 && _isConnected);

        await TickWatchdog();
        await TickWatchdog();
        await TickWatchdog();
    }

    [Fact] void should_have_ended_the_old_stream() => _first.Disposals.ShouldEqual(1);
    [Fact] void should_still_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_not_reconnect_again() => _servedBy.Count.ShouldEqual(2);
    [Fact] void should_report_only_the_invalidation_as_a_disconnect() => _disconnectedCalls.ShouldEqual(1);
}
