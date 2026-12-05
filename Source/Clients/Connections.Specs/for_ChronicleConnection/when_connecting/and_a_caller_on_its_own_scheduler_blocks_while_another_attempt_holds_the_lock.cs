// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Clients;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection.when_connecting;

/// <summary>
/// An Orleans grain turn, or anything else with a scheduler of its own, blocks on connect as a synchronous services
/// read does, while another attempt holds the connect lock. When the lock was handed to that caller, the rest of its
/// connect was scheduled back onto the thread it was blocking, so it held the lock forever without ever starting an
/// attempt - and the safeguard that replaces a stuck lock only looked at attempts that had started (#6550).
/// </summary>
public class and_a_caller_on_its_own_scheduler_blocks_while_another_attempt_holds_the_lock : given.a_connection_with_several_endpoints
{
    protected override int ConnectTimeout => 5;
    protected override IReadOnlyList<ChronicleServerAddress> Servers => [_a];

    readonly ConcurrentExclusiveSchedulerPair _grainScheduler = new(TaskScheduler.Default, maxConcurrencyLevel: 1);
    readonly TaskCompletionSource _grainConnectStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _grainTurn;
    Exception _reconnectError;

    async Task Because()
    {
        // The watchdog's attempt holds the lock while its handshake is in flight.
        _streams[_a] = Observable.Never<ConnectionKeepAlive>;
        _ = _connection.Reconnect();
        await WaitUntil(() => _connectsPerServer.GetValueOrDefault(_a) == 1);
        await _time.WhenNextTimer();

        _grainTurn = Task.Factory.StartNew(
            () =>
            {
                // Split the synchronous services read's Connect().GetResult() so the holder can be released
                // after the grain has invoked Connect, but before the grain's connect can finish.
                var connecting = _connection.Connect();
                _grainConnectStarted.SetResult();
                connecting.GetAwaiter().GetResult();
            },
            CancellationToken.None,
            TaskCreationOptions.None,
            _grainScheduler.ExclusiveScheduler);
        await _grainConnectStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        // The kernel answers again, and the holder's handshake runs out of time, handing the lock on.
        _streams[_a] = Healthy;
        _time.Advance(TimeSpan.FromSeconds(ConnectTimeout + 1));

        await Catch.Exception(() => _grainTurn.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
        _reconnectError = await Catch.Exception(() => _connection.Reconnect().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System));
    }

    [Fact] void should_complete_the_call_from_the_blocked_scheduler() => _grainTurn.IsCompleted.ShouldBeTrue();
    [Fact] void should_let_the_watchdog_reconnect() => _reconnectError.ShouldBeNull();
    [Fact] void should_be_connected() => _isConnected.ShouldBeTrue();
    [Fact] void should_not_time_out_waiting_for_the_lock() => _logger.Messages.ShouldNotContain(_ => _.StartsWith("Gave up waiting"));
}
